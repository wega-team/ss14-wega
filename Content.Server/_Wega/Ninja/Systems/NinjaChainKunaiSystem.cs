using System.Numerics;
using Content.Server.Weapons.Ranged.Systems;
using Content.Shared.Mobs.Components;
using Content.Shared.Ninja.Components;
using Content.Shared.Popups;
using Content.Shared.Projectiles;
using Content.Shared.Stunnable;
using Content.Shared.Timing.Components;
using Content.Shared.Timing.Systems;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Prototypes;

namespace Content.Server.Ninja.Systems;

/// <summary>
/// Handles the Chain Kunai ability: fires a kunai projectile that pulls the victim to the ninja and knocks them down.
/// </summary>
public sealed partial class NinjaChainKunaiSystem : EntitySystem
{
    [Dependency] private NinjaCloakSystem _cloak = default!;
    [Dependency] private GunSystem _guns = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SpaceNinjaSystem _ninja = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private UseDelaySystem _useDelay = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    private static readonly EntProtoId Kunai = "ChainKunaiNinja";
    private const string SuitDisableDelayId = "suit_powers";
    private const float ChainKunaiCharge = 20f;
    private const float KunaiSpeed = 50f;

    private static readonly SoundSpecifier KunaiThrowSound =
        new SoundPathSpecifier("/Audio/_Wega/Weapons/Kunai/short-clang-of-metal-links.ogg");

    /// <summary>
    /// Maps a live kunai entity back to the ninja who threw it.
    /// Cleaned up in <see cref="OnKunaiShutdown"/>.
    /// </summary>
    private readonly Dictionary<EntityUid, EntityUid> _kunaiNinja = new();

    #region Ability

    [SubscribeLocalEvent]
    private void OnChainKunai(Entity<NinjaSuitComponent> ent, ref ChainKunaiEvent args)
    {
        var user = args.Performer;
        if (_cloak.TryRevealCloak(user))
            return;

        args.Handled = true;
        if (TryComp<UseDelayComponent>(ent, out var delay) &&
            _useDelay.IsDelayed((ent, delay), SuitDisableDelayId))
            return;

        if (!_ninja.TryUseCharge(user, ChainKunaiCharge))
        {
            _popup.PopupCursor(Loc.GetString("ninja-no-power"), user);
            return;
        }

        _audio.PlayPvs(KunaiThrowSound, user);

        var kunai = SpawnAtPosition(Kunai, Transform(user).Coordinates);
        var kunaiComp = EnsureComp<ChainKunaiProjectileComponent>(kunai);
        kunaiComp.Ninja = user;
        _kunaiNinja[kunai] = user;
        Dirty(kunai, kunaiComp);

        var direction = GetThrowDirection(user, args.Target);
        _guns.ShootProjectile(kunai, direction, Vector2.Zero, user, user, KunaiSpeed);
    }

    /// <summary>
    /// Returns a unit vector pointing from <paramref name="user"/> towards <paramref name="target"/>.
    /// </summary>
    private Vector2 GetThrowDirection(EntityUid user, EntityCoordinates target)
    {
        var ninjaMapPos = _transform.GetMapCoordinates(user);
        var targetMapPos = _transform.ToMapCoordinates(target);
        return (targetMapPos.Position - ninjaMapPos.Position).Normalized();
    }

    #endregion

    #region Projectile hit

    [SubscribeLocalEvent]
    private void OnProjectileHit(Entity<ChainKunaiProjectileComponent> ent, ref ProjectileHitEvent args)
    {
        var victim = args.Target;
        if (!HasComp<MobStateComponent>(victim))
            return;

        // Prefer the live lookup map, fall back to the component in case the map entry
        // was already cleaned up but the projectile is still resolving.
        if (!_kunaiNinja.TryGetValue(ent.Owner, out var ninja))
            ninja = ent.Comp.Ninja;

        if (!Exists(ninja) || ninja == victim)
            return;

        if (!TryComp<PhysicsComponent>(victim, out var physics))
            return;

        var delta = _transform.GetWorldPosition(ninja) - _transform.GetWorldPosition(victim);
        if (delta == Vector2.Zero)
            return;

        _physics.SetLinearVelocity(victim, delta.Normalized() * ent.Comp.PullSpeed, body: physics);
        _stun.TryKnockdown(victim, ent.Comp.KnockdownDuration, true);
    }

    [SubscribeLocalEvent]
    private void OnKunaiShutdown(Entity<ChainKunaiProjectileComponent> ent, ref ComponentShutdown args)
    {
        _kunaiNinja.Remove(ent.Owner);
    }

    #endregion
}
