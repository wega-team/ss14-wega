using Content.Server.Body.Components;
using Content.Server.Inventory;
using Content.Shared.Alert;
using Content.Shared.CombatMode;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.DoAfter;
using Content.Shared.Garrotte;
using Content.Shared.Grab.Components;
using Content.Shared.Grab.Events;
using Content.Shared.Grab.Systems;
using Content.Shared.Hands;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.IdentityManagement;
using Content.Shared.Input;
using Content.Shared.Inventory.VirtualItem;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Pulling.Systems;
using Content.Shared.Ninja.Components;
using Content.Shared.Popups;
using Content.Shared.Speech.EntitySystems;
using Content.Shared.Standing;
using Content.Shared.StatusEffectNew;
using Content.Shared.Strangulation;
using Content.Shared.Throwing;
using Content.Shared.Verbs;
using Robust.Shared.Input.Binding;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server.Strangulation
{
    public sealed partial class StrangulationSystem : SharedStrangulationSystem
    {
        [Dependency] private AlertsSystem _alerts = default!;
        [Dependency] private SharedCombatModeSystem _combatModeSystem = default!;
        [Dependency] private DamageableSystem _damage = default!;
        [Dependency] private SharedDoAfterSystem _doAfterSystem = default!;
        [Dependency] private GrabSystem _grab = default!;
        [Dependency] private SharedHandsSystem _hands = default!;
        [Dependency] private MobStateSystem _mobStateSystem = default!;
        [Dependency] private SharedPopupSystem _popupSystem = default!;
        [Dependency] private PullingSystem _pulling = default!;
        [Dependency] private StatusEffectsSystem _statusEffect = default!;
        [Dependency] private StutteringSystem _stutteringSystem = default!;
        [Dependency] private IGameTiming _timing = default!;
        [Dependency] private SharedTransformSystem _transform = default!;
        [Dependency] private VirtualItemSystem _virtualItemSystem = default!;

        private static readonly ProtoId<DamageTypePrototype> Asphyxiation = "Asphyxiation";
        private static readonly EntProtoId Muted = "StatusEffectMuted";
        private const float StrangleDamagePerSecond = 2.5f;

        public override void Initialize()
        {
            base.Initialize();

            CommandBinds.Builder
                .Bind(ContentKeyFunctions.Strangle, new PointerInputCmdHandler(BindStrangle))
                .Register<StrangulationSystem>();
        }

        public override void Update(float frameTime)
        {
            base.Update(frameTime);

            var now = _timing.CurTime;
            var query = EntityQueryEnumerator<StrangulationComponent>();
            while (query.MoveNext(out var uid, out var component))
            {
                _stutteringSystem.DoStutter(uid, TimeSpan.FromSeconds(5), refresh: true);
                if (now < component.NextDamageTime)
                    continue;

                component.NextDamageTime = now + TimeSpan.FromSeconds(1.0);
                _damage.TryChangeDamage(uid, component.Damage, true);
            }
        }

        #region Grab integration

        [SubscribeLocalEvent]
        private void OnGrabPhaseEscalated(EntityUid uid, GrabbedComponent component, ref GrabPhaseEscalatedEvent args)
        {
            if (args.NewPhase == 3)
                StartStrangulationFromGrab(args.Grabber, args.Victim);
        }

        [SubscribeLocalEvent]
        private void OnGrabReleased(EntityUid uid, GrabbedComponent component, ref GrabReleasedEvent args)
        {
            if (!TryComp<StrangulationComponent>(args.Victim, out var strangle))
                return;

            if (strangle.DoAfterId != null)
                return;

            StopStrangle(args.Grabber, args.Victim);
        }

        /// <summary>
        /// Starts strangulation instantly without DoAfter — used when grab reaches phase 3.
        /// </summary>
        private void StartStrangulationFromGrab(EntityUid strangler, EntityUid target)
        {
            if (HasComp<StrangulationComponent>(target))
                return;

            Strangle(strangler, target, doAfterId: null);
        }

        #endregion

        [SubscribeLocalEvent]
        private void AddStrangleVerb(EntityUid uid, RespiratorComponent component, GetVerbsEvent<AlternativeVerb> args)
        {
            if (!args.CanInteract || !args.CanAccess)
                return;

            if (!CanStrangle(args.User, uid, component))
                return;

            AlternativeVerb verb = new()
            {
                Priority = 1,
                Text = Loc.GetString("strangle-verb"),
                Category = VerbCategory.Interaction,
                Act = () =>
                {
                    TryStartStrangle(args.User, args.Target);
                },
            };
            args.Verbs.Add(verb);
        }

        [SubscribeLocalEvent]
        private void StrangleDelayDoAfter(EntityUid strangler, RespiratorComponent component, ref StrangulationDelayDoAfterEvent args)
        {
            if (args.Handled)
                return;

            var target = args.Target ?? default;
            if (args.Cancelled)
                return;

            StartStrangleDoAfter(args.User, target);
            args.Handled = true;
        }

        [SubscribeLocalEvent]
        private void StrangleDoAfter(EntityUid strangler, RespiratorComponent component, ref StrangulationDoAfterEvent args)
        {
            if (args.Handled)
                return;

            var target = args.Target ?? default;
            _statusEffect.TryAddStatusEffectDuration(target, Muted, TimeSpan.FromSeconds(3f));

            if (args.Cancelled)
            {
                StopStrangle(strangler, target);
                return;
            }

            args.Handled = true;
            args.Repeat = true;
        }

        [SubscribeLocalEvent]
        private void BreakFreeDoAfter(EntityUid target, StrangulationComponent component, ref BreakFreeDoAfterEvent args)
        {
            if (args.Handled)
                return;

            if (args.DoAfter.Completed)
            {
                if (component.DoAfterId != null)
                    _doAfterSystem.Cancel(component.DoAfterId.Value);

                if (component.Strangler != null)
                {
                    if (HasComp<GrabbedComponent>(target))
                        _grab.ReleaseGrab(component.Strangler.Value);
                    else
                        StopStrangle(component.Strangler.Value, target);
                }
                return;
            }

            args.Handled = true;
        }

        [SubscribeLocalEvent]
        private void OnVirtualItemDeleted(EntityUid uid, StrangulationComponent component, VirtualItemDeletedEvent args)
        {
            if (!HasComp<StrangulationComponent>(args.BlockingEntity))
                return;

            StopStrangle(args.User, args.BlockingEntity);
        }

        [SubscribeLocalEvent]
        private void OnThrow(EntityUid uid, StrangulationComponent component, BeforeThrowEvent args)
        {
            if (!HasComp<VirtualItemComponent>(args.ItemUid))
                return;

            StopStrangle(uid, args.ItemUid);
        }

        [SubscribeLocalEvent]
        private void OnThrowGarrotte(Entity<GarrotteComponent> garrotte, ref GotUnequippedHandEvent args)
        {
            _doAfterSystem.Cancel(garrotte.Comp.DoAfterId);
            garrotte.Comp.DoAfterId = null;
        }

        [SubscribeLocalEvent]
        private void OnBreakFreeStrangleAlert(EntityUid uid, StrangulationComponent component, ref BreakFreeStrangleAlertEvent args)
        {
            if (args.Handled)
                return;

            StartBreakFreeDoAfter(uid, component);
            args.Handled = true;
        }

        private bool BindStrangle(ICommonSession? playerSession, EntityCoordinates coordinates, EntityUid target)
        {
            var strangler = playerSession?.AttachedEntity ?? default;
            if (!CanStrangle(strangler, target))
                return false;

            TryStartStrangle(strangler, target);
            return false;
        }

        private void TryStartStrangle(EntityUid strangler, EntityUid target)
            => StartStrangulationDelayDoAfter(strangler, target);

        private bool CanStrangle(EntityUid strangler, EntityUid target, RespiratorComponent? component = null)
        {
            if (!Resolve(target, ref component, false))
                return false;

            if (HasComp<StrangulationComponent>(target))
                return false;

            if (HasComp<EnergyNettedComponent>(target))
                return false;

            if (!_mobStateSystem.IsAlive(strangler))
                return false;

            if (!CheckDistance(strangler, target))
                return false;

            TryComp<StranglerComponent>(target, out var stranglerComp);
            if (stranglerComp != null && strangler == stranglerComp.Target)
                return false;

            if (!CheckGarrotte(strangler, out _) && _hands.CountFreeHands(strangler) <= 1)
                return false;

            return true;
        }

        private void StartStrangulationDelayDoAfter(EntityUid strangler, EntityUid target)
        {
            if (strangler == target)
                _popupSystem.PopupEntity(Loc.GetString("strangle-delay-start-self"), target, target, PopupType.Medium);
            else
                _popupSystem.PopupEntity(Loc.GetString("strangle-delay-start"), target, target, PopupType.LargeCaution);

            var time = CheckGarrotte(strangler, out _) ? 1 : 1.5;

            var doAfterDelay = TimeSpan.FromSeconds(time);
            var doAfterEventArgs = new DoAfterArgs(EntityManager, strangler, doAfterDelay,
                new StrangulationDelayDoAfterEvent(), strangler, target, target)
            {
                BreakOnMove = true,
                NeedHand = true
            };
            _doAfterSystem.TryStartDoAfter(doAfterEventArgs, out _);
        }

        private void StartStrangleDoAfter(EntityUid strangler, EntityUid target)
        {
            if (strangler == target)
            {
                _popupSystem.PopupEntity(Loc.GetString("strangle-start-self-internal"),
                    target, target, PopupType.Medium);
                _popupSystem.PopupEntity(Loc.GetString("strangle-start-self-external", ("target", Identity.Entity(target, EntityManager))),
                    strangler, Filter.PvsExcept(strangler), true, PopupType.Medium);
            }
            else
            {
                _popupSystem.PopupEntity(Loc.GetString("strangle-start-internal"),
                    target, target, PopupType.LargeCaution);
                _popupSystem.PopupEntity(Loc.GetString("strangle-start-external", ("strangler", Identity.Entity(strangler, EntityManager)), ("target", Identity.Entity(target, EntityManager))),
                    target, Filter.PvsExcept(target), true, PopupType.MediumCaution);
            }

            var doAfterDelay = TimeSpan.FromSeconds(3);
            var doAfterEventArgs = new DoAfterArgs(EntityManager, strangler, doAfterDelay,
                new StrangulationDoAfterEvent(), strangler, target, target)
            {
                MovementThreshold = 0.02f,
                RequireCanInteract = true
            };

            _doAfterSystem.TryStartDoAfter(doAfterEventArgs, out var doAfterId);
            Strangle(strangler, target, doAfterId);
        }

        private void StartBreakFreeDoAfter(EntityUid user, StrangulationComponent component)
        {
            _popupSystem.PopupEntity(Loc.GetString("strangle-break-free", ("name", user)), user, PopupType.Medium);
            var doAfterDelay = component.IsStrangledGarrotte == false ? TimeSpan.FromSeconds(5) : TimeSpan.FromSeconds(15);
            var doAfterEventArgs = new DoAfterArgs(EntityManager, user, doAfterDelay,
                new BreakFreeDoAfterEvent(), user)
            {
                MovementThreshold = 0.02f,
                NeedHand = true,
                RequireCanInteract = true
            };

            _doAfterSystem.TryStartDoAfter(doAfterEventArgs, out var doAfterId);
            component.BreakFreeDoAfterId = doAfterId;
        }

        private void Strangle(EntityUid strangler, EntityUid target, DoAfterId? doAfterId)
        {
            EnsureComp<StranglerComponent>(strangler, out var stranglerComp);
            EnsureComp<StrangulationComponent>(target, out var strangulationComp);

            stranglerComp.Target = target;
            strangulationComp.DoAfterId = doAfterId;
            strangulationComp.Strangler = strangler;

            if (CheckGarrotte(strangler, out var garrotteComp) && garrotteComp != null)
            {
                strangulationComp.IsStrangledGarrotte = true;
                strangulationComp.Damage = garrotteComp.GarrotteDamage;
                garrotteComp.DoAfterId = doAfterId;
            }
            else
            {
                strangulationComp.Damage = new DamageSpecifier
                {
                    DamageDict = { { Asphyxiation, StrangleDamagePerSecond } },
                };
            }

            if (target != strangler)
            {
                var dropEvent = new DropHandItemsEvent();
                RaiseLocalEvent(target, ref dropEvent);
            }

            _combatModeSystem.SetDisarmFailChance(target, 0.9f);
            if (!HasComp<GrabbedComponent>(target))
            {
                _pulling.TryStartPull(strangler, target);
            }
            _virtualItemSystem.TrySpawnVirtualItemInHand(target, strangler);
            _virtualItemSystem.TrySpawnVirtualItemInHand(target, strangler);

            _alerts.ShowAlert(target, strangulationComp.StrangledAlert);
        }

        private void StopStrangle(EntityUid strangler, EntityUid target)
        {
            if (!TryComp<StrangulationComponent>(target, out var comp))
                return;

            if (comp.DoAfterId != null)
                _doAfterSystem.Cancel(comp.DoAfterId.Value);

            if (comp.BreakFreeDoAfterId != null)
                _doAfterSystem.Cancel(comp.BreakFreeDoAfterId.Value);

            comp.Cancelled = true;

            _alerts.ClearAlert(target, comp.StrangledAlert);
            _stutteringSystem.DoStutter(target, TimeSpan.FromSeconds(0), true);
            _combatModeSystem.SetDisarmFailChance(target, 0.75f);

            RemComp<StranglerComponent>(strangler);
            RemComp<StrangulationComponent>(target);

            _virtualItemSystem.DeleteInHandsMatching(strangler, target);
        }

        private bool CheckGarrotte(EntityUid strangler, out GarrotteComponent? garrotteComp)
        {
            var heldEntity = _hands.GetActiveItem(strangler);
            if (TryComp<GarrotteComponent>(heldEntity, out var comp))
            {
                garrotteComp = comp;
                return true;
            }

            garrotteComp = null;
            return false;
        }

        private bool CheckDistance(EntityUid strangler, EntityUid target)
        {
            var stranglerPosition = _transform.GetWorldPosition(strangler);
            var targetPosition = _transform.GetWorldPosition(target);
            var distance = (stranglerPosition - targetPosition).Length();
            if (distance > 0.7f)
                return false;

            return true;
        }
    }
}
