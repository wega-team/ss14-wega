using System.Linq;
using Content.Server._Wega.AutoDust;
using Content.Server.Ninja.Components;
using Content.Server.Shuttles.Components;
using Content.Server.Shuttles.Systems;
using Content.Shared._Wega.NinjaVisor;
using Content.Shared.Actions.Components;
using Content.Shared.Clothing.Components;
using Content.Shared.Clothing.EntitySystems;
using Content.Shared.Hands;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Humanoid;
using Content.Shared.Interaction.Components;
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;
using Content.Shared.Item;
using Content.Shared.Ninja;
using Content.Shared.Ninja.Components;
using Content.Shared.Popups;
using Content.Shared.Shuttles.Components;
using Content.Shared.Throwing;
using Content.Shared.Toggleable;
using Robust.Server.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Random;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Server.Ninja.Systems;

public sealed partial class SpiderOSSystem : EntitySystem
{
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;
    [Dependency] private ClothingSystem _clothing = default!;
    [Dependency] private AutoDustSystem _autoDust = default!;
    [Dependency] private AppearanceSystem _appearance = default!;
    [Dependency] private SharedItemSystem _item = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private NinjaSuitSystem _ninjaSuit = default!;
    [Dependency] private ShuttleConsoleSystem _consoleSystem = default!;
    [Dependency] private ShuttleSystem _shuttle = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private MapSystem _map = default!;
    [Dependency] private NinjaJetpackSystem _jetpack = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    private const string NinjaActionsRsi = "_Wega/Actions/ninja.rsi";
    private float _coordTimer;

    /// <summary>
    /// Equipment slots that must all be filled for a valid ninja loadout.
    /// Slot names are also used in the "missing slot" error messages shown in the terminal.
    /// </summary>
    private static readonly (string Slot, string Name)[] NinjaSlots =
    [
        ("jumpsuit", "Ninja Jumpsuit"),
        ("outerClothing", "Ninja Suit"),
        ("mask", "Ninja Mask"),
        ("head", "Ninja Helmet"),
        ("gloves", "Ninja Gloves"),
        ("shoes", "Ninja Boots"),
    ];

    /// <summary>
    /// Delay (in milliseconds) after each init phase before the next phase starts.
    /// Total ≈ 20 seconds across 14 phases.
    /// </summary>
    private static readonly int[] InitPhaseDelays =
    [
#if DEBUG
        50,
        50,
        50,
        50,
        50,
        50,
        50,
        50,
        50,
        50,
        50,
        50,
        50,
        500,
#else
        1500,
        2500,
        2000,
        2000,
        1500,
        1000,
        500,
        1500,
        500,
        2500,
        500,
        1500,
        1500,
        1000,
#endif
    ];

    /// <summary>
    /// Loc keys for each init phase message, indexed by phase number.
    /// </summary>
    private static readonly LocId[] InitMessageKeys =
    [
        "ninja-spider-os-init-0",
        "ninja-spider-os-init-1",
        "ninja-spider-os-init-2",
        "ninja-spider-os-init-3",
        "ninja-spider-os-init-4",
        "ninja-spider-os-init-5",
        "ninja-spider-os-init-6",
        "ninja-spider-os-init-7",
        "ninja-spider-os-init-8",
        "ninja-spider-os-init-9",
        "ninja-spider-os-init-10",
        "ninja-spider-os-init-11",
        "ninja-spider-os-init-12",
        "ninja-spider-os-init-13",
    ];

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        CleanupStaleShuttleSessions();
        TryBroadcastStateRefresh(frameTime);
    }

    #region Session guards

    [SubscribeLocalEvent]
    private void OnUnequipAttempt(Entity<SpiderOSSessionComponent> ent, ref IsUnequippingTargetAttemptEvent args)
    {
        args.Cancel();
    }

    // While SpiderOS is open, the ninja can't drop the katana out of their hands.
    [SubscribeLocalEvent]
    private void OnDropAttempt(Entity<SpiderOSSessionComponent> ent, ref DropAttemptEvent args)
    {
        if (HasHeldKatana(ent.Owner))
            args.Cancel();
    }

    // While SpiderOS is open, the ninja can't throw the katana out of their hands.
    [SubscribeLocalEvent]
    private void OnThrowAttempt(Entity<SpiderOSSessionComponent> ent, ref ThrowAttemptEvent args)
    {
        if (HasComp<EnergyKatanaComponent>(args.ItemUid))
            args.Cancel();
    }

    #endregion

    #region BUI open/close

    [SubscribeLocalEvent]
    private void OnOpened(Entity<SpiderOSComponent> ent, ref BoundUIOpenedEvent args)
    {
        var user = args.Actor;
        var comp = ent.Comp;

        if (!ValidateAccess(ent, user))
            return;

        if (!comp.IsActivated)
        {
            var isFemale = TryComp<HumanoidProfileComponent>(user, out var profile)
                           && profile.Sex == Sex.Female;
            comp.SuitGender = isFemale ? NinjaSuitGender.Female : NinjaSuitGender.Male;
        }

        LinkShuttle(comp, user);
        ApplyStyles(user, comp);
        SendState(ent.Owner, comp, user: user);

        EnsureComp<SpiderOSSessionComponent>(user);
    }

    /// <summary>
    /// Validates that <paramref name="user"/> is allowed to open this SpiderOS: the suit must be
    /// worn by a real ninja (not an impostor), the full loadout must be equipped, and a katana
    /// must be carried. Closes the UI and dusts impostors on failure.
    /// </summary>
    private bool ValidateAccess(Entity<SpiderOSComponent> ent, EntityUid user)
    {
        if (TryComp<ClothingComponent>(ent, out _))
        {
            if (!_inventory.TryGetSlotEntity(user, "outerClothing", out var worn) || worn != ent.Owner)
            {
                _ui.CloseUi(ent.Owner, SpiderOSUiKey.Key, user);
                return false;
            }

            // Suit is worn — dust the impostor.
            if (!HasComp<SpaceNinjaComponent>(user))
            {
                _ui.CloseUi(ent.Owner, SpiderOSUiKey.Key, user);
                _autoDust.DustEntity(user);
                return false;
            }
        }

        if (GetMissingLoadoutSlots(user).Count > 0 || !HasKatana(user))
        {
            _ui.CloseUi(ent.Owner, SpiderOSUiKey.Key, user);
            return false;
        }

        return true;
    }

    [SubscribeLocalEvent]
    private void OnClosed(Entity<SpiderOSComponent> ent, ref BoundUIClosedEvent args)
    {
        if (ent.Comp.IsInitializing)
        {
            _ui.OpenUi(ent.Owner, SpiderOSUiKey.Key, args.Actor);
            return;
        }

        RemComp<SpiderOSSessionComponent>(args.Actor);
    }

    #endregion

    #region Messages

    [SubscribeLocalEvent]
    private void OnSetAbility(Entity<SpiderOSComponent> ent, ref SpiderOSSetAbilityMessage msg)
    {
        var comp = ent.Comp;
        if (comp.IsActivated)
            return;

        if (msg.Row < 0 || msg.Row >= comp.AbilityChoices.Length)
            return;

        if (Enum.IsDefined((NinjaAbilityChoice)msg.Choice))
            comp.AbilityChoices[msg.Row] = (NinjaAbilityChoice)msg.Choice;

        Dirty(ent, comp);
        SendState(ent.Owner, comp, user: msg.Actor);
    }

    [SubscribeLocalEvent]
    private void OnSetStyle(Entity<SpiderOSComponent> ent, ref SpiderOSSetStyleMessage msg)
    {
        var comp = ent.Comp;

        switch (msg.Slot)
        {
            case 0:
                if (Enum.IsDefined((NinjaSuitGender)msg.Index))
                    comp.SuitGender = (NinjaSuitGender)msg.Index;
                break;
            case 1:
                if (Enum.IsDefined((NinjaSuitStyle)msg.Index))
                    comp.SuitStyleVariant = (NinjaSuitStyle)msg.Index;
                break;
            case 2:
                if (Enum.IsDefined((NinjaSuitColor)msg.Index))
                    comp.SuitColor = (NinjaSuitColor)msg.Index;
                break;
        }

        ApplyStyles(msg.Actor, comp);
        Dirty(ent, comp);
        SendState(ent.Owner, comp, user: msg.Actor);
    }

    [SubscribeLocalEvent]
    private void OnFTLToPlayer(Entity<SpiderOSComponent> ent, ref SpiderOSFTLToPlayerMessage msg)
    {
        var comp = ent.Comp;
        var user = msg.Actor;

        if (comp.LinkedShuttle == null || TerminatingOrDeleted(comp.LinkedShuttle.Value))
            return;

        if (!Exists(user))
            return;

        var shuttleUid = comp.LinkedShuttle.Value;
        if (!TryComp<ShuttleComponent>(shuttleUid, out var shuttleComp))
            return;

        if (!TryComp<MapGridComponent>(shuttleUid, out var shuttleGrid))
        {
            SendState(ent.Owner, comp, new[] { Loc.GetString("ninja-spider-os-error-ftl-blocked", ("reason", Loc.GetString("ninja-spider-os-error-ftl-reason-no-grid"))) }, user);
            return;
        }

        if (!_shuttle.CanFTL(shuttleUid, out var reason))
        {
            SendState(ent.Owner, comp, new[] { Loc.GetString("ninja-spider-os-error-ftl-blocked", ("reason", reason)) }, user);
            return;
        }

        var userMapUid = Transform(user).MapUid;
        if (userMapUid == null)
            return;

        var userWorldPos = _transform.GetWorldPosition(user);
        var shuttleAABB = shuttleGrid.LocalAABB;

        var grids = new List<Entity<MapGridComponent>>();
        for (var i = 0; i < 20; i++)
        {
            var offsetAngle = _random.NextAngle();
            var offset = offsetAngle.ToVec() * _random.NextFloat(5f, 10f);
            var targetPos = userWorldPos + offset;

            var box2 = Box2.CenteredAround(targetPos, shuttleAABB.Size);
            var box2Rot = new Box2Rotated(box2, Angle.Zero, targetPos);

            grids.Clear();
            _map.FindGridsIntersecting(userMapUid.Value, box2Rot, ref grids);
            if (grids.Count == 0)
            {
                _shuttle.FTLToCoordinates(shuttleUid, shuttleComp,
                    new EntityCoordinates(userMapUid.Value, targetPos), Angle.Zero);
                return;
            }
        }

        SendState(ent.Owner, comp, new[] { Loc.GetString("ninja-spider-os-error-ftl-no-space", ("reason", Loc.GetString("ninja-spider-os-error-ftl-reason-surrounded"))) }, user);
    }

    [SubscribeLocalEvent]
    private void OnFTLToFacility(Entity<SpiderOSComponent> ent, ref SpiderOSFTLToFacilityMessage msg)
    {
        var comp = ent.Comp;
        var user = msg.Actor;

        if (comp.LinkedShuttle == null || TerminatingOrDeleted(comp.LinkedShuttle.Value))
            return;

        if (comp.LinkedFacility == null || TerminatingOrDeleted(comp.LinkedFacility.Value))
            return;

        if (!Exists(user))
            return;

        var shuttleUid = comp.LinkedShuttle.Value;
        if (!TryComp<ShuttleComponent>(shuttleUid, out var shuttleComp))
            return;

        if (!_shuttle.CanFTL(shuttleUid, out var reason))
        {
            SendState(ent.Owner, comp, new[] { Loc.GetString("ninja-spider-os-error-ftl-blocked", ("reason", reason)) }, user);
            return;
        }

        var facilityUid = comp.LinkedFacility.Value;
        var facilityMapUid = Transform(facilityUid).MapUid;
        if (facilityMapUid == null)
            return;

        var facilityWorldPos = _transform.GetWorldPosition(facilityUid);

        var offsetAngle = _random.NextAngle();
        var offset = offsetAngle.ToVec() * _random.NextFloat(80f, 100f);
        var targetPos = facilityWorldPos + offset;

        _shuttle.FTLToCoordinates(shuttleUid, shuttleComp,
            new EntityCoordinates(facilityMapUid.Value, targetPos), Angle.Zero);
    }

    #endregion

    #region Activation

    [SubscribeLocalEvent]
    private void OnActivate(Entity<SpiderOSComponent> ent, ref SpiderOSActivateMessage msg)
    {
        var user = msg.Actor;
        var comp = ent.Comp;
        if (!Exists(user))
            return;

        if (comp.IsActivated || comp.IsInitializing)
            return;

        if (!HasComp<SpaceNinjaComponent>(user))
        {
            _autoDust.DustEntity(user);
            return;
        }

        var missing = GetMissingLoadoutSlots(user);
        if (missing.Count > 0)
        {
            var errors = missing
                .Select(name => Loc.GetString("ninja-spider-os-error-missing-slot", ("slot", name)))
                .ToArray();
            SendState(ent.Owner, comp, errors, user: user);
            return;
        }

        comp.IsInitializing = true;
        comp.TerminalFinished = false;
        comp.CurrentTerminalLine = null;
        SendState(ent.Owner, comp, user: user);

        RunInitPhase(ent.Owner, comp, user, 0);
    }

    private void RunInitPhase(EntityUid suitUid, SpiderOSComponent comp, EntityUid user, int phase)
    {
        if (TerminatingOrDeleted(suitUid) || TerminatingOrDeleted(user))
            return;

        comp.CurrentTerminalLine = Loc.GetString(InitMessageKeys[phase]);

        ApplyInitPhaseEffect(suitUid, comp, user, phase);

        SendState(suitUid, comp, user: user);

        var nextPhase = phase + 1;
        var delay = phase < InitPhaseDelays.Length ? InitPhaseDelays[phase] : 2000;

        if (nextPhase < InitMessageKeys.Length)
            Timer.Spawn(delay, () => RunInitPhase(suitUid, comp, user, nextPhase));
        else
            Timer.Spawn(delay, () => FinishInit(suitUid, comp, user));
    }

    /// <summary>
    /// Applies the side effect of a given init phase, if the phase has one:
    /// 5 = lock gear as unremoveable, 7 = apply suit styles, 9 = grant chosen abilities.
    /// </summary>
    private void ApplyInitPhaseEffect(EntityUid suitUid, SpiderOSComponent comp, EntityUid user, int phase)
    {
        switch (phase)
        {
            case 5:
                LockGear(user);
                break;
            case 7:
                ApplyStyles(user, comp);
                break;
            case 9:
                _ninjaSuit.GrantChosenAbilities(suitUid, user, comp.AbilityChoices);
                UpdateActionBackgrounds(user, comp);
                comp.IsActivated = true;
                Dirty(suitUid, comp);
                break;
        }
    }

    private void LockGear(EntityUid user)
    {
        foreach (var (slot, _) in NinjaSlots)
        {
            if (_inventory.TryGetSlotEntity(user, slot, out var item))
                EnsureComp<UnremoveableComponent>(item.Value);
        }
    }

    private void FinishInit(EntityUid suitUid, SpiderOSComponent comp, EntityUid user)
    {
        if (TerminatingOrDeleted(suitUid) || TerminatingOrDeleted(user))
            return;

        comp.IsInitializing = false;
        comp.TerminalFinished = true;
        SendState(suitUid, comp, user: user);
    }

    #endregion

    #region Styles

    public void ApplyStyles(EntityUid user, SpiderOSComponent comp)
    {
        ApplyApparelStyles(user, comp);
        ApplyKatanaStyle(user, comp);
        ApplyHeadsetStyle(user, comp);
        ApplyVisorStyle(user, comp);
        UpdateActionBackgrounds(user, comp);
    }

    private void ApplyApparelStyles(EntityUid user, SpiderOSComponent comp)
    {
        if (_inventory.TryGetSlotEntity(user, "outerClothing", out var suit))
        {
            _clothing.SetEquippedState(suit.Value,
                SpiderOSComponent.GetSuitEquippedState(comp.SuitGender, comp.SuitStyleVariant, comp.SuitColor));
            _appearance.SetData(suit.Value, NinjaColorVisuals.SuitVariant,
                SpiderOSComponent.GetSuitVariant(comp.SuitGender, comp.SuitStyleVariant, comp.SuitColor));

            _jetpack.UpdateParticleColor(suit.Value);
        }

        if (_inventory.TryGetSlotEntity(user, "mask", out var mask))
        {
            _clothing.SetEquippedState(mask.Value,
                SpiderOSComponent.GetMaskEquippedState(comp.SuitStyleVariant, comp.SuitColor));
            _appearance.SetData(mask.Value, NinjaColorVisuals.MaskVariant,
                SpiderOSComponent.GetMaskVariant(comp.SuitStyleVariant, comp.SuitColor));
        }

        if (_inventory.TryGetSlotEntity(user, "gloves", out var gloves))
        {
            _clothing.SetEquippedState(gloves.Value,
                SpiderOSComponent.GetGlovesEquippedState(comp.SuitStyleVariant, comp.SuitColor));
            _appearance.SetData(gloves.Value, NinjaColorVisuals.GlovesVariant,
                SpiderOSComponent.GetGlovesVariant(comp.SuitStyleVariant, comp.SuitColor));
        }

        if (_inventory.TryGetSlotEntity(user, "head", out var helmet))
        {
            _clothing.SetEquippedState(helmet.Value,
                SpiderOSComponent.GetHelmetEquippedState(comp.SuitStyleVariant));
            _appearance.SetData(helmet.Value, NinjaColorVisuals.HelmetVariant,
                SpiderOSComponent.GetHelmetVariant(comp.SuitStyleVariant));
        }
    }

    private void ApplyKatanaStyle(EntityUid user, SpiderOSComponent comp)
    {
        if (FindKatana(user) is not { } katana)
            return;

        var colorName = comp.SuitColor switch
        {
            NinjaSuitColor.Red => "red",
            NinjaSuitColor.Blue => "blue",
            _ => "green",
        };

        var slot = _clothing.GetClothingSlot(katana);
        var state = slot == "back"
            ? SpiderOSComponent.GetKatanaEquippedBackState(comp.SuitColor)
            : SpiderOSComponent.GetKatanaEquippedBeltState(comp.SuitColor);

        _clothing.SetEquippedState(katana, state);
        _appearance.SetData(katana, NinjaColorVisuals.KatanaColor, (int)comp.SuitColor);
        _item.SetHeldPrefix(katana, colorName);
    }

    [SubscribeLocalEvent]
    private void OnKatanaEquipped(EntityUid uid, EnergyKatanaComponent katana, GotEquippedEvent args)
    {
        if (!_inventory.TryGetSlotEntity(args.EquipTarget, "outerClothing", out var suit))
            return;

        if (!TryComp<SpiderOSComponent>(suit.Value, out var spider))
            return;

        var state = args.Slot == "back"
            ? SpiderOSComponent.GetKatanaEquippedBackState(spider.SuitColor)
            : SpiderOSComponent.GetKatanaEquippedBeltState(spider.SuitColor);

        _clothing.SetEquippedState(uid, state);
    }

    private void ApplyHeadsetStyle(EntityUid user, SpiderOSComponent comp)
    {
        if (_inventory.TryGetSlotEntity(user, "ears", out var headset)
            && HasComp<NinjaHeadsetComponent>(headset.Value))
        {
            _appearance.SetData(headset.Value, NinjaColorVisuals.HeadsetVariant,
                SpiderOSComponent.GetHeadsetVariant(comp.SuitStyleVariant, comp.SuitColor));
        }
    }

    private void ApplyVisorStyle(EntityUid user, SpiderOSComponent comp)
    {
        if (!_inventory.TryGetSlotEntity(user, "eyes", out var visor)
            || !TryComp<NinjaVisorComponent>(visor.Value, out var visorComp))
            return;

        var color = comp.SuitColor switch
        {
            NinjaSuitColor.Red => Color.FromHex("#FF2200"),
            NinjaSuitColor.Blue => Color.FromHex("#0066FF"),
            _ => Color.FromHex("#00FF33"), // Green
        };

        visorComp.NightVisionColor = color;
        _appearance.SetData(visor.Value, ToggleableVisuals.Color, color);
    }

    /// <summary>
    /// Pushes the current suit color into <see cref="ActionBackgroundComponent"/> on every ninja
    /// ability attached to <paramref name="user"/>. The client <c>ActionButton</c> reads that component
    /// to draw the per-color background and (optionally) animated "ready" state.
    /// </summary>
    private void UpdateActionBackgrounds(EntityUid user, SpiderOSComponent comp)
    {
        if (!TryComp<ActionsComponent>(user, out var actionsComp))
            return;

        var colorName = comp.SuitColor switch
        {
            NinjaSuitColor.Red => "red",
            NinjaSuitColor.Blue => "blue",
            _ => "green",
        };

        var bg = new SpriteSpecifier.Rsi(new ResPath(NinjaActionsRsi), $"background_{colorName}");
        var bgActive = new SpriteSpecifier.Rsi(new ResPath(NinjaActionsRsi), $"background_{colorName}_active");
        foreach (var actionUid in actionsComp.Actions)
        {
            if (!TryComp<ActionBackgroundComponent>(actionUid, out var bgComp))
                continue;

            bgComp.Background = bg;
            bgComp.BackgroundActive = bgActive;
            Dirty(actionUid, bgComp);
        }
    }

    #endregion

    #region Shuttle

    /// <summary>
    /// Links the shuttle and facility on the same map as the user.
    /// Only searches by map when not yet linked — preserves the link after the shuttle flies away.
    /// </summary>
    private void LinkShuttle(SpiderOSComponent comp, EntityUid user)
    {
        // Keep existing valid link so the shuttle can be found after it leaves the planet.
        if (comp.LinkedShuttle != null && !TerminatingOrDeleted(comp.LinkedShuttle.Value))
            return;

        var userMap = Transform(user).MapID;

        var shutQ = EntityQueryEnumerator<NinjaShuttleComponent>();
        while (shutQ.MoveNext(out var uid, out _))
        {
            if (Transform(uid).MapID != userMap)
                continue;

            comp.LinkedShuttle = uid;
            break;
        }

        var facQ = EntityQueryEnumerator<NinjaFacilityComponent>();
        while (facQ.MoveNext(out var uid, out _))
        {
            if (Transform(uid).MapID != userMap)
                continue;

            comp.LinkedFacility = uid;
            break;
        }
    }

    [SubscribeLocalEvent]
    private void OnOpenShuttleConsole(Entity<SpiderOSComponent> ent, ref SpiderOSOpenShuttleConsoleMessage msg)
    {
        var comp = ent.Comp;
        if (comp.LinkedShuttle == null || TerminatingOrDeleted(comp.LinkedShuttle.Value))
            return;

        var shuttleUid = comp.LinkedShuttle.Value;
        var consoleQ = EntityQueryEnumerator<ShuttleConsoleComponent>();
        while (consoleQ.MoveNext(out var consoleUid, out var consoleComp))
        {
            if (Transform(consoleUid).GridUid != shuttleUid)
                continue;

            OpenShuttleConsoleForUser(consoleUid, consoleComp, msg.Actor);
            break;
        }
    }

    /// <summary>
    /// Opens the shuttle console UI for <paramref name="actor"/> and registers them as its pilot.
    /// </summary>
    private void OpenShuttleConsoleForUser(EntityUid consoleUid, ShuttleConsoleComponent consoleComp, EntityUid actor)
    {
        var session = EnsureComp<NinjaShuttleConsoleSessionComponent>(actor);
        session.ConsoleUid = consoleUid;

        // requireInputValidation=false and interactionRange=-1 are set in the ninja planet map YAML,
        // so TryOpenUi bypasses all validation and the update-loop map-distance check.
        if (!_ui.TryOpenUi(consoleUid, ShuttleConsoleUiKey.Key, actor))
            return;

        EnsureComp<PilotComponent>(actor);
        _consoleSystem.AddPilot(consoleUid, actor, consoleComp);
    }

    #endregion

    #region Update ticks

    /// <summary>
    /// Removes session components for pilots whose shuttle console UI has been closed.
    /// </summary>
    private void CleanupStaleShuttleSessions()
    {
        var consoleQuery = EntityQueryEnumerator<NinjaShuttleConsoleSessionComponent>();
        while (consoleQuery.MoveNext(out var actorUid, out var session))
        {
            if (_ui.IsUiOpen(session.ConsoleUid, ShuttleConsoleUiKey.Key, actorUid))
                continue;

            RemComp<NinjaShuttleConsoleSessionComponent>(actorUid);
            _consoleSystem.RemovePilot(actorUid);
        }
    }

    /// <summary>
    /// Every 2 seconds, broadcasts a fresh BUI state to every actor with an open SpiderOS
    /// so the GPS coordinates and shuttle link status stay current.
    /// </summary>
    private void TryBroadcastStateRefresh(float frameTime)
    {
        _coordTimer += frameTime;
        if (_coordTimer < 2f)
            return;

        _coordTimer = 0f;

        var sessQuery = EntityQueryEnumerator<SpiderOSSessionComponent>();
        while (sessQuery.MoveNext(out var userUid, out _))
        {
            if (!_inventory.TryGetSlotEntity(userUid, "outerClothing", out var suitEnt))
                continue;

            if (!TryComp<SpiderOSComponent>(suitEnt.Value, out var spiderComp))
                continue;

            SendState(suitEnt.Value, spiderComp, user: userUid);
        }
    }

    #endregion

    #region Helpers

    private bool HasHeldKatana(EntityUid user)
    {
        foreach (var held in _hands.EnumerateHeld(user))
        {
            if (HasComp<EnergyKatanaComponent>(held))
                return true;
        }

        return false;
    }

    private bool HasKatana(EntityUid user)
    {
        if (_inventory.TryGetSlotEntity(user, "belt", out var belt)
            && HasComp<EnergyKatanaComponent>(belt.Value))
            return true;

        return HasHeldKatana(user);
    }

    /// <summary>
    /// Finds the ninja's energy katana, checking the belt / back slots first, then held hands.
    /// </summary>
    private EntityUid? FindKatana(EntityUid user)
    {
        foreach (var slot in new[] { "belt", "back" })
        {
            if (_inventory.TryGetSlotEntity(user, slot, out var k)
                && HasComp<EnergyKatanaComponent>(k.Value))
                return k.Value;
        }

        foreach (var held in _hands.EnumerateHeld(user))
        {
            if (HasComp<EnergyKatanaComponent>(held))
                return held;
        }

        return null;
    }

    private List<string> GetMissingLoadoutSlots(EntityUid user)
    {
        var missing = new List<string>();
        foreach (var (slot, name) in NinjaSlots)
        {
            if (!_inventory.TryGetSlotEntity(user, slot, out _))
                missing.Add(name);
        }

        return missing;
    }

    private void SendState(EntityUid uid, SpiderOSComponent comp, string[]? errors = null, EntityUid? user = null)
    {
        var state = BuildState(comp, errors, user);
        _ui.SetUiState(uid, SpiderOSUiKey.Key, state);

        if (errors is not { Length: > 0 } || user is not { } recipient)
            return;

        foreach (var error in errors)
        {
            _popup.PopupCursor(error, recipient);
        }
    }

    /// <summary>
    /// Builds the BUI state to send to clients from the current component state,
    /// the optional error list (shown in the terminal), and the optional user
    /// (whose GPS coordinates are shown in the UI).
    /// </summary>
    private SpiderOSBoundUserInterfaceState BuildState(
        SpiderOSComponent comp,
        string[]? errors,
        EntityUid? user)
    {
        var (coordX, coordY, inNullspace) = ResolveCoords(user);

        int shuttleCoordX = 0, shuttleCoordY = 0;
        var shuttleLinked = comp.LinkedShuttle != null && !TerminatingOrDeleted(comp.LinkedShuttle.Value);
        if (shuttleLinked)
        {
            var shuttPos = _transform.GetMapCoordinates(comp.LinkedShuttle!.Value);
            shuttleCoordX = (int)shuttPos.Position.X;
            shuttleCoordY = (int)shuttPos.Position.Y;
        }

        var abilityChoices = new int[comp.AbilityChoices.Length];
        for (var i = 0; i < comp.AbilityChoices.Length; i++)
            abilityChoices[i] = (int)comp.AbilityChoices[i];

        var state = new SpiderOSBoundUserInterfaceState(
            (int)comp.SuitGender,
            (int)comp.SuitStyleVariant,
            (int)comp.SuitColor,
            comp.IsActivated,
            abilityChoices,
            errors,
            shuttleLinked,
            coordX,
            coordY,
            inNullspace,
            shuttleCoordX,
            shuttleCoordY,
            comp.IsInitializing,
            comp.CurrentTerminalLine,
            comp.TerminalFinished);

        return state;
    }

    /// <summary>
    /// Resolves the user's GPS coordinates for display in SpiderOS.
    /// Returns <c>(0, 0, true)</c> when the user is null or in nullspace.
    /// </summary>
    private (int X, int Y, bool InNullspace) ResolveCoords(EntityUid? user)
    {
        if (user == null)
            return (0, 0, true);

        var pos = _transform.GetMapCoordinates(user.Value);
        if (pos.MapId == MapId.Nullspace)
            return (0, 0, true);

        return ((int)pos.Position.X, (int)pos.Position.Y, false);
    }

    #endregion
}
