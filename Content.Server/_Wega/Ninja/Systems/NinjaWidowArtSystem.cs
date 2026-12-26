using System.Linq;
using System.Numerics;
using Content.Shared.Actions.Events;
using Content.Shared.Alert;
using Content.Shared.Body;
using Content.Shared.Clothing;
using Content.Shared.CombatMode;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Hands.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Mobs.Components;
using Content.Shared.MouseRotator;
using Content.Shared.Ninja.Components;
using Content.Shared.Popups;
using Content.Shared.Projectiles;
using Content.Shared.Standing;
using Content.Shared.StatusEffectNew;
using Content.Shared.Stunnable;
using Content.Shared.Throwing;
using Content.Shared.Weapons.Melee.Events;
using Content.Server.Surgery;
using Content.Shared.Chemistry.Components;
using Content.Shared.Grab.Events;
using Content.Shared.Ninja;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server.Ninja.Systems;

/// <summary>
/// Implements the Creeping Widow martial art for the space ninja:
/// - Concentration HUD icon, 15 s cooldown after a successful combo
/// - Projectile reflection (50 % chance) when holding a katana and concentrated
/// - Energy Tornado  H/D/H/H — push all nearby mobs within 1.5 tiles; ninja spins 1.5 s
/// - Palm Strike     H/H/H   — knock back target; victim can't stand 3 s
/// - Wrist Lock      Help/H  — force target to drop held item
/// - Neck Slice      D/H/D   — instant kill downed target (katana in off-hand; long cooldown)
/// - Neck Strike             — mutes target 15 s + damage when grabbed from behind while concentrated
/// </summary>
public sealed partial class NinjaWidowArtSystem : EntitySystem
{
    [Dependency] private AlertsSystem _alerts = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private DamageableSystem _damage = default!;
    [Dependency] private SurgerySystem _surgery = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private StatusEffectsSystem _statusEffect = default!;
    [Dependency] private ThrowingSystem _throwing = default!;
    [Dependency] private SharedTransformSystem _xform = default!;
    [Dependency] private SharedCombatModeSystem _combatMode = default!;

    private const float PushSpeed = 8f;
    private const float TornadoRange = 1.5f;
    private const float TornadoSpinSpeed = 20f;
    private const int MaxComboHistory = 4;

    private static readonly EntProtoId MuteStatusEffect = "StatusEffectMuted";

    private static readonly SoundSpecifier TornadoSound = new SoundPathSpecifier("/Audio/Effects/thudswoosh.ogg");
    private static readonly SoundSpecifier KickSound = new SoundPathSpecifier("/Audio/Effects/hit_kick.ogg");
    private static readonly SoundSpecifier SnapSound = new SoundPathSpecifier("/Audio/Effects/Emotes/snap1.ogg");
    private static readonly SoundSpecifier NeckSliceSound = new SoundPathSpecifier("/Audio/_Wega/Effects/katana-slice-loud.ogg");

    private static readonly DamageSpecifier NeckStrikeDamage = new()
    {
        DamageDict =
        {
            { "Asphyxiation", 20 },
            { "Blunt", 5 },
        },
    };

    /// <summary>
    /// Semantic names for the recognized combo sequences. Using an enum instead of raw
    /// strings ensures that adding a new combo requires updating <see cref="ExecuteCombo"/>.
    /// </summary>
    private enum WidowCombo
    {
        Tornado,
        NeckSlice,
        PalmStrike,
        WristLock,
    }

    // Combos checked longest-first to avoid prefix conflicts.
    private static readonly (WidowInput[] Pattern, WidowCombo Combo)[] Combos =
    {
        (new[] { WidowInput.Harm, WidowInput.Disarm, WidowInput.Harm, WidowInput.Harm }, WidowCombo.Tornado),
        (new[] { WidowInput.Disarm, WidowInput.Harm, WidowInput.Disarm }, WidowCombo.NeckSlice),
        (new[] { WidowInput.Harm, WidowInput.Harm, WidowInput.Harm }, WidowCombo.PalmStrike),
        (new[] { WidowInput.Help, WidowInput.Harm }, WidowCombo.WristLock),
    };

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<NinjaConcentrationComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            ExpireStaleCombo(uid, comp, now);
            TransitionCooldownIfExpired(uid, comp, now);
            TickTornadoSpin(uid, comp, now, frameTime);
        }
    }

    #region Public API

    /// <summary>
    /// Called from <see cref="NinjaSuitSystem"/> when the suit is already equipped and the player
    /// picks this art via SpiderOS.
    /// </summary>
    public void GrantWidowArt(EntityUid suitUid, EntityUid user)
    {
        EnsureComp<NinjaWidowArtComponent>(suitUid);
        ActivateConcentration(user);
    }

    #endregion

    #region Suit equip / unequip

    [SubscribeLocalEvent]
    private void OnSuitEquipped(Entity<NinjaWidowArtComponent> ent, ref ClothingGotEquippedEvent args)
    {
        ActivateConcentration(args.Wearer);
    }

    [SubscribeLocalEvent]
    private void OnSuitUnequipped(Entity<NinjaWidowArtComponent> ent, ref ClothingGotUnequippedEvent args)
    {
        if (TryComp<NinjaConcentrationComponent>(args.Wearer, out var comp))
            _alerts.ClearAlert(args.Wearer, comp.ConcentrationAlert);

        RemCompDeferred<NinjaConcentrationComponent>(args.Wearer);
    }

    private void ActivateConcentration(EntityUid user)
    {
        var comp = EnsureComp<NinjaConcentrationComponent>(user);
        comp.AlertShowingCooldown = false;

        _alerts.ShowAlert(user, comp.ConcentrationAlert, GetReadySeverity(user));
    }

    /// <summary>
    /// Severity for the "ready" concentration alert, chosen so the icon matches the ninja's
    /// SpiderOS suit colour: 1 = green, 2 = red, 3 = blue (defaults to green).
    /// </summary>
    private short GetReadySeverity(EntityUid user)
    {
        if (!TryComp<SpaceNinjaComponent>(user, out var ninja)
            || ninja.Suit is not { } suit
            || !TryComp<SpiderOSComponent>(suit, out var spider))
            return 1; // green — default when the suit/SpiderOS isn't available

        return spider.SuitColor switch
        {
            NinjaSuitColor.Red => 2,
            NinjaSuitColor.Blue => 3,
            _ => 1, // green
        };
    }

    #endregion

    #region Combo input recording

    [SubscribeLocalEvent]
    private void OnUnarmedHit(Entity<NinjaConcentrationComponent> attacker, ref MeleeHitEvent args)
    {
        // Unarmed: the ninja entity is both user and weapon; only fire for actual hits.
        if (attacker.Owner != args.User || !args.IsHit || args.HitEntities.Count == 0)
            return;

        RecordInput(attacker.Owner, args.HitEntities.First(), WidowInput.Harm);
    }

    [SubscribeLocalEvent]
    private void OnTargetDisarmed(Entity<BodyComponent> target, ref DisarmAttemptEvent args)
    {
        RecordInput(args.DisarmerUid, target.Owner, WidowInput.Disarm);
    }

    [SubscribeLocalEvent]
    private void OnTargetHelped(Entity<BodyComponent> target, ref InteractHandEvent args)
    {
        // In combat mode, "help" intent is not an input — the user is attempting an attack.
        if (_combatMode.IsInCombatMode(args.User))
            return;

        RecordInput(args.User, target.Owner, WidowInput.Help);
    }

    private void RecordInput(EntityUid user, EntityUid target, WidowInput input)
    {
        if (!TryComp<NinjaConcentrationComponent>(user, out var comp))
            return;

        // Combos only work on creatures (mobs), not items or structures — includes critted mobs.
        if (!HasComp<MobStateComponent>(target))
            return;

        var now = _timing.CurTime;
        if (now < comp.CooldownEnd)
            return; // On cooldown, art unavailable.

        if (comp.ComboTarget != target)
        {
            ClearCombo(user, comp);
            comp.ComboTarget = target;
        }

        comp.ComboHistory.Add(input);
        comp.LastInputTime = now;

        if (comp.ComboHistory.Count > MaxComboHistory)
            comp.ComboHistory.RemoveAt(0);

        Dirty(user, comp);
        CheckCombos(user, target, comp, now);
    }

    private void CheckCombos(EntityUid user, EntityUid target, NinjaConcentrationComponent comp, TimeSpan now)
    {
        foreach (var (pattern, combo) in Combos)
        {
            if (!HistoryEndsWith(comp.ComboHistory, pattern))
                continue;

            ExecuteCombo(combo, user, target, comp, now);
            return;
        }
    }

    private static bool HistoryEndsWith(List<WidowInput> history, WidowInput[] pattern)
    {
        if (history.Count < pattern.Length)
            return false;

        var offset = history.Count - pattern.Length;
        for (var i = 0; i < pattern.Length; i++)
        {
            if (history[offset + i] != pattern[i])
                return false;
        }

        return true;
    }

    #endregion

    #region Combo execution

    private void ExecuteCombo(WidowCombo combo, EntityUid user, EntityUid target, NinjaConcentrationComponent comp, TimeSpan now)
    {
        switch (combo)
        {
            case WidowCombo.Tornado:
                ExecuteTornado(user, target, comp, now);
                break;
            case WidowCombo.PalmStrike:
                ExecutePalmStrike(user, target);
                break;
            case WidowCombo.WristLock:
                ExecuteWristLock(user, target);
                break;
            case WidowCombo.NeckSlice:
                ExecuteNeckSlice(user, target, comp, now);
                return;
        }

        SetCooldown(user, comp, comp.ConcentrationCooldown, now);
    }

    private void ExecuteTornado(EntityUid user, EntityUid target, NinjaConcentrationComponent comp, TimeSpan now)
    {
        PushAndKnockdownNearbyMobs(user);

        // Ninja spins visually for 1.5 s. FixedRotation defaults to true for mobs;
        // must disable it first to allow rotation.
        RemComp<MouseRotatorComponent>(user);
        comp.TornadoSpinUntil = now + TimeSpan.FromSeconds(0.75);

        _audio.PlayPvs(TornadoSound, user);
        _popup.PopupEntity(Loc.GetString("widow-art-tornado"), user, user);
        _popup.PopupEntity(Loc.GetString("widow-art-tornado-target"), target, Filter.PvsExcept(user), true);
    }

    /// <summary>
    /// Pushes and knocks down all mobs within <see cref="TornadoRange"/> of <paramref name="user"/>,
    /// excluding the user themselves. Uses a custom mob-only radial push because
    /// <c>RepulseAttractSystem</c> uses SingularityLayer which skips mobs.
    /// </summary>
    private void PushAndKnockdownNearbyMobs(EntityUid user)
    {
        var userCoords = _xform.GetMapCoordinates(user);
        foreach (var (mob, _) in _lookup.GetEntitiesInRange<MobStateComponent>(userCoords, TornadoRange))
        {
            if (mob == user)
                continue;

            PushAway(user, mob);

            TryComp<CrawlerComponent>(mob, out var crawler);
            _stun.TryKnockdown((mob, crawler), TimeSpan.FromSeconds(2));
        }
    }

    private void ExecutePalmStrike(EntityUid user, EntityUid target)
    {
        PushAway(user, target);

        // Victim cannot stand for 3 seconds.
        TryComp<CrawlerComponent>(target, out var crawler);
        _stun.TryKnockdown((target, crawler), TimeSpan.FromSeconds(3));

        _audio.PlayPvs(KickSound, target);
        _popup.PopupEntity(Loc.GetString("widow-art-palm-strike"), user, user);
    }

    private void ExecuteWristLock(EntityUid user, EntityUid target)
    {
        if (!TryDropAllItems(target))
            return;

        _audio.PlayPvs(SnapSound, target);
        _popup.PopupEntity(Loc.GetString("widow-art-wrist-lock"), user, user);
        _popup.PopupEntity(Loc.GetString("widow-art-wrist-lock-target"), target, Filter.PvsExcept(user), true);
    }

    private void ExecuteNeckSlice(EntityUid user, EntityUid target, NinjaConcentrationComponent comp, TimeSpan now)
    {
        if (!IsDown(target))
        {
            _popup.PopupEntity(Loc.GetString("widow-art-neck-slice-fail-standing"), user, user);
            return;
        }

        if (!HasKatanaInInactiveHand(user))
        {
            _popup.PopupEntity(Loc.GetString("widow-art-neck-slice-fail-no-katana"), user, user);
            return;
        }

        _surgery.TryDecapitate(target, user);
        _audio.PlayPvs(NeckSliceSound, target);

        _popup.PopupEntity(Loc.GetString("widow-art-neck-slice"), user, user);
        _popup.PopupEntity(Loc.GetString("widow-art-neck-slice-target"), target, Filter.PvsExcept(user), true);

        SetCooldown(user, comp, comp.NeckSliceCooldown, now);
    }

    #endregion

    #region Projectile reflection

    [SubscribeLocalEvent]
    private void OnProjectileHit(Entity<NinjaConcentrationComponent> ent, ref ProjectileReflectAttemptEvent args)
    {
        if (args.Cancelled)
            return;

        var now = _timing.CurTime;
        if (now < ent.Comp.CooldownEnd)
            return;

        if (!HasKatanaInHand(ent.Owner))
            return;

        if (!_random.Prob(0.5f))
            return;

        ReflectProjectile(args.ProjUid);

        args.Cancelled = true;
        _popup.PopupEntity(Loc.GetString("widow-art-reflect"), ent.Owner, ent.Owner);
    }

    private void ReflectProjectile(EntityUid projUid)
    {
        if (!TryComp<PhysicsComponent>(projUid, out var body))
            return;

        var vel = _physics.GetMapLinearVelocity(projUid, component: body);
        _physics.SetLinearVelocity(projUid, -vel, body: body);
    }

    #endregion

    #region Neck Strike (grab from behind → mute + damage + cooldown)

    [SubscribeLocalEvent]
    private void OnGrabStarted(Entity<NinjaConcentrationComponent> grabber, ref GrabStartedEvent args)
    {
        RecordInput(grabber.Owner, args.Victim, WidowInput.Grab);

        var now = _timing.CurTime;
        if (now < grabber.Comp.CooldownEnd)
            return;

        if (!IsBehindTarget(grabber.Owner, args.Victim))
            return;

        ApplyNeckStrike(args.Victim);

        _audio.PlayPvs(KickSound, args.Victim);
        SetCooldown(grabber.Owner, grabber.Comp, grabber.Comp.ConcentrationCooldown, now);
        _popup.PopupEntity(Loc.GetString("widow-art-neck-strike"), grabber.Owner, grabber.Owner);
        _popup.PopupEntity(Loc.GetString("widow-art-neck-strike-target"), args.Victim, Filter.PvsExcept(grabber.Owner), true);
    }

    /// <summary>
    /// Applies the muted status and asphyxiation/blunt damage for a successful Neck Strike.
    /// </summary>
    private void ApplyNeckStrike(EntityUid victim)
    {
        _statusEffect.TryAddStatusEffectDuration(victim, MuteStatusEffect, TimeSpan.FromSeconds(15));
        _damage.TryChangeDamage(victim, NeckStrikeDamage, true);
    }

    #endregion

    #region Helpers

    private void PushAway(EntityUid from, EntityUid target)
    {
        if (HasComp<ChiurizinStasisComponent>(target))
            return;

        var fromPos = _xform.GetWorldPosition(from);
        var targetPos = _xform.GetWorldPosition(target);
        var dir = targetPos - fromPos;

        dir = dir == Vector2.Zero ? Vector2.UnitY : Vector2.Normalize(dir);
        if (TryComp<PhysicsComponent>(target, out var physics) &&
            (physics.BodyType & (BodyType.Dynamic | BodyType.KinematicController)) == 0)
        {
            _physics.SetLinearVelocity(target, dir * PushSpeed, body: physics);
        }
        else
        {
            _throwing.TryThrow(target, dir * PushSpeed, PushSpeed, from, pushbackRatio: 0f, recoil: false);
        }
    }

    /// <summary>
    /// Drops every item <paramref name="target"/> is holding, from every hand.
    /// Returns true if at least one item was dropped.
    /// </summary>
    private bool TryDropAllItems(EntityUid target)
    {
        // Collect held items first — TryDrop mutates the hands, so we can't drop mid-enumeration.
        var heldItems = new List<EntityUid>();
        foreach (var handId in _hands.EnumerateHands(target))
        {
            if (_hands.TryGetHeldItem(target, handId, out var held))
                heldItems.Add(held.Value);
        }

        var dropped = false;
        foreach (var item in heldItems)
        {
            if (_hands.TryDrop(target, item, checkActionBlocker: false))
                dropped = true;
        }

        return dropped;
    }

    private bool IsDown(EntityUid uid)
        => TryComp<StandingStateComponent>(uid, out var s) && !s.Standing;

    private bool HasKatanaInHand(EntityUid uid)
    {
        foreach (var held in _hands.EnumerateHeld(uid))
        {
            if (HasComp<EnergyKatanaComponent>(held))
                return true;
        }
        return false;
    }

    private bool HasKatanaInInactiveHand(EntityUid uid)
    {
        if (!TryComp<HandsComponent>(uid, out var hands))
            return false;

        var activeId = hands.ActiveHandId;
        foreach (var handId in _hands.EnumerateHands((uid, hands)))
        {
            if (handId == activeId)
                continue;

            if (_hands.TryGetHeldItem((uid, hands), handId, out var held)
                && HasComp<EnergyKatanaComponent>(held.Value))
                return true;
        }
        return false;
    }

    private bool IsBehindTarget(EntityUid attacker, EntityUid target)
    {
        var attackerPos = _xform.GetWorldPosition(attacker);
        var targetPos = _xform.GetWorldPosition(target);
        var targetFacing = _xform.GetWorldRotation(target).ToWorldVec();

        var toAttacker = attackerPos - targetPos;
        if (toAttacker == Vector2.Zero)
            return false;

        return Vector2.Dot(targetFacing, Vector2.Normalize(toAttacker)) < 0f;
    }

    private void SetCooldown(EntityUid uid, NinjaConcentrationComponent comp, TimeSpan duration, TimeSpan now)
    {
        comp.CooldownEnd = now + duration;
        comp.AlertShowingCooldown = true;
        ClearCombo(uid, comp);

        _alerts.ShowAlert(uid, comp.ConcentrationAlert, 0, (now, comp.CooldownEnd), showCooldown: true);
    }

    private void ClearCombo(EntityUid uid, NinjaConcentrationComponent comp)
    {
        comp.ComboHistory.Clear();
        comp.ComboTarget = null;
        Dirty(uid, comp);
    }

    #endregion

    #region Update ticks

    private void ExpireStaleCombo(EntityUid uid, NinjaConcentrationComponent comp, TimeSpan now)
    {
        if (comp.ComboHistory.Count > 0 && now - comp.LastInputTime > comp.ComboResetTime)
            ClearCombo(uid, comp);
    }

    /// <summary>
    /// Transitions the concentration alert from "cooldown" to "active" exactly once,
    /// the moment <see cref="NinjaConcentrationComponent.CooldownEnd"/> passes.
    /// </summary>
    private void TransitionCooldownIfExpired(EntityUid uid, NinjaConcentrationComponent comp, TimeSpan now)
    {
        if (!comp.AlertShowingCooldown || now < comp.CooldownEnd)
            return;

        comp.AlertShowingCooldown = false;
        _alerts.ShowAlert(uid, comp.ConcentrationAlert, severity: GetReadySeverity(uid));
    }

    private void TickTornadoSpin(EntityUid uid, NinjaConcentrationComponent comp, TimeSpan now, float frameTime)
    {
        if (comp.TornadoSpinUntil <= TimeSpan.Zero)
            return;

        if (now >= comp.TornadoSpinUntil)
        {
            comp.TornadoSpinUntil = TimeSpan.Zero;
            if (HasComp<CombatModeComponent>(uid))
                EnsureComp<MouseRotatorComponent>(uid);

            return;
        }

        var xform = Transform(uid);
        _xform.SetLocalRotation(uid, xform.LocalRotation + Angle.FromDegrees(TornadoSpinSpeed * 60f * frameTime), xform);
    }

    #endregion
}
