using Content.Server.NPC.HTN;
using Content.Server.Ninja.Components;
using Content.Shared.Mindshield.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.NPC.Components;
using Content.Shared.NPC.Systems;
using Content.Shared.Ninja.Components;
using Content.Shared.Popups;
using Content.Shared.Timing.Components;
using Content.Shared.Timing.Systems;
using Content.Shared.Weapons.Melee;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Spawners;
using Robust.Shared.Timing;

namespace Content.Server.Ninja.Systems;

public sealed partial class NinjaEnergyClonesSystem : EntitySystem
{
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private NinjaCloakSystem _cloak = default!;
    [Dependency] private SpaceNinjaSystem _ninja = default!;
    [Dependency] private NpcFactionSystem _faction = default!;
    [Dependency] private UseDelaySystem _useDelay = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private IGameTiming _timing = default!;

    // Spawns queued by melee-swing detection inside Update. Flushed after the main loop
    // so we don't mutate the EntityQuery we're currently iterating.
    private readonly List<(EntityCoordinates Coords, EntityUid Ninja, float Remaining)> _pendingSpawns = new();

    private const float EnergyClonesCharge = 300f;
    private const int CloneCount = 2;
    private const float TargetScanInterval = 2f;
    private const float ScanRadius = 15f;
    private const string SuitDisableDelayId = "suit_powers";

    private static readonly EntProtoId CloneProto = "MobNinjaEnergyClone";

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<NinjaEnergyCloneComponent, NpcFactionMemberComponent>();
        while (query.MoveNext(out var uid, out var clone, out var faction))
        {
            var ent = (uid, clone);
            if (TryRemoveInvalidClone(ent))
                continue;

            TryDetectMeleeAttack(ent);
            TryScanForTarget(ent, faction, frameTime);
        }

        FlushPendingSpawns();
    }

    #region Ability

    [SubscribeLocalEvent]
    private void OnEnergyClones(Entity<NinjaSuitComponent> ent, ref NinjaEnergyClonesEvent args)
    {
        var user = args.Performer;
        if (_cloak.TryRevealCloak(user))
            return;

        args.Handled = true;
        if (TryComp<UseDelayComponent>(ent, out var delay) &&
            _useDelay.IsDelayed((ent, delay), SuitDisableDelayId))
            return;

        if (!_ninja.TryUseCharge(user, EnergyClonesCharge))
        {
            _popup.PopupEntity(Loc.GetString("ninja-no-power"), user, user);
            return;
        }

        SpawnInitialClones(user);
    }

    private void SpawnInitialClones(EntityUid user)
    {
        var userCoords = Transform(user).Coordinates;
        for (var i = 0; i < CloneCount; i++)
        {
            var offset = _random.NextAngle().ToVec() * _random.NextFloat(0.5f, 1.5f);
            SpawnClone(userCoords.Offset(offset), user);
        }
    }

    /// <summary>
    /// Spawns a bare clone at <paramref name="coords"/>, linked to <paramref name="ninja"/>.
    /// Does not apply any spawn cooldown or timed lifetime — callers set those as needed.
    /// </summary>
    private EntityUid SpawnClone(EntityCoordinates coords, EntityUid ninja)
    {
        var clone = SpawnAtPosition(CloneProto, coords);
        EnsureComp<NinjaEnergyCloneComponent>(clone).Ninja = ninja;
        EnsureComp<NinjaCloneVisualComponent>(clone).NinjaUid = ninja;
        _faction.IgnoreEntity((clone, null), (ninja, null));

        return clone;
    }

    #endregion

    #region Clone ticking

    /// <summary>
    /// Removes the clone if it's no longer valid (its ninja is gone, or the clone itself is dead).
    /// Returns true if the clone was removed and the caller should skip further processing.
    /// </summary>
    private bool TryRemoveInvalidClone(Entity<NinjaEnergyCloneComponent> ent)
    {
        var (uid, clone) = ent;

        // If the ninja that spawned this clone is gone, remove the clone — otherwise its
        // networked NinjaUid reference points at a deleted entity and breaks PVS serialization.
        if (!Exists(clone.Ninja) || TerminatingOrDeleted(clone.Ninja))
        {
            // Clear the stale networked reference first so PVS doesn't try to map a dead entity.
            if (TryComp<NinjaCloneVisualComponent>(uid, out var staleVisual))
            {
                staleVisual.NinjaUid = EntityUid.Invalid;
                Dirty(uid, staleVisual);
            }

            QueueDel(uid);
            return true;
        }

        if (TryComp<MobStateComponent>(uid, out var mobState) && mobState.CurrentState == MobState.Dead)
        {
            QueueDel(uid);
            return true;
        }

        return false;
    }

    /// <summary>
    /// Detects a completed melee swing (<c>NextAttack</c> advanced) and with 50% chance queues a
    /// child clone for spawning on the next Update, inheriting the parent's remaining lifetime.
    /// </summary>
    private void TryDetectMeleeAttack(Entity<NinjaEnergyCloneComponent> ent)
    {
        if (!TryComp<MeleeWeaponComponent>(ent, out var melee))
            return;

        if (melee.NextAttack == ent.Comp.LastNextAttack)
            return;

        ent.Comp.LastNextAttack = melee.NextAttack;
        if (!_random.Prob(0.5f))
            return;

        var remaining = 1f;
        if (TryComp<TimedDespawnComponent>(ent, out var timed))
            remaining = timed.Lifetime;

        if (remaining < 0.1f)
            return;

        var offset = _random.NextAngle().ToVec() * _random.NextFloat(0.5f, 1.5f);
        _pendingSpawns.Add((Transform(ent).Coordinates.Offset(offset), ent.Comp.Ninja, remaining));
    }

    /// <summary>
    /// Periodically checks for a nearby MindShielded hostile and, if found, points the clone's
    /// HTN blackboard at them as the primary target.
    /// </summary>
    private void TryScanForTarget(
        Entity<NinjaEnergyCloneComponent> ent,
        NpcFactionMemberComponent faction,
        float frameTime)
    {
        ent.Comp.TargetScanTimer += frameTime;
        if (ent.Comp.TargetScanTimer < TargetScanInterval)
            return;

        ent.Comp.TargetScanTimer = 0f;

        EntityUid? mindshieldTarget = null;
        foreach (var target in _faction.GetNearbyHostiles((ent.Owner, faction, null), ScanRadius))
        {
            if (HasComp<MindShieldComponent>(target))
            {
                mindshieldTarget = target;
                break;
            }
        }

        if (mindshieldTarget != null && TryComp<HTNComponent>(ent, out var htn))
            htn.Blackboard.SetValue("Target", mindshieldTarget.Value);
    }

    #endregion

    #region Delayed spawns

    /// <summary>
    /// Spawns all clones queued by <see cref="TryDetectMeleeAttack"/> during the current Update,
    /// then clears the queue.
    /// </summary>
    private void FlushPendingSpawns()
    {
        if (_pendingSpawns.Count == 0)
            return;

        var spawnCooldown = _timing.CurTime + TimeSpan.FromSeconds(3);
        foreach (var (coords, ninja, remaining) in _pendingSpawns)
        {
            // Don't spawn orphan clones if the ninja that spawned them is already gone.
            if (!Exists(ninja) || TerminatingOrDeleted(ninja))
                continue;

            SpawnChildClone(coords, ninja, remaining, spawnCooldown);
        }

        _pendingSpawns.Clear();
    }

    private void SpawnChildClone(EntityCoordinates coords, EntityUid ninja, float remaining, TimeSpan spawnCooldown)
    {
        var child = SpawnClone(coords, ninja);
        EnsureComp<TimedDespawnComponent>(child).Lifetime = remaining;

        var childClone = EnsureComp<NinjaEnergyCloneComponent>(child);
        childClone.LastNextAttack = spawnCooldown;

        if (TryComp<MeleeWeaponComponent>(child, out var childMelee))
            childMelee.NextAttack = spawnCooldown;
    }

    #endregion
}
