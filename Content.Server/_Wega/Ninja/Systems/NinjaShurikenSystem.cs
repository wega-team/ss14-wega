using System.Numerics;
using Content.Server.Ninja.Components;
using Content.Server.Weapons.Ranged.Systems;
using Content.Shared.Ninja.Components;
using Content.Shared.Physics;
using Content.Shared.Popups;
using Content.Shared.Throwing;
using Content.Shared.Timing.Components;
using Content.Shared.Timing.Systems;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Physics.Events;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server.Ninja.Systems;

/// <summary>
/// Makes ninja throwing stars fly through windows and grilles (GlassLayer entities without Opaque).
/// Also increases their throw speed, and handles the Shuriken Volley ability that fires a burst of
/// three shuriken projectiles one after another at a chosen location (the same projectile a ninja
/// borg's launcher fires).
/// </summary>
public sealed partial class NinjaShurikenSystem : EntitySystem
{
    [Dependency] private NinjaCloakSystem _cloak = default!;
    [Dependency] private GunSystem _guns = default!;
    [Dependency] private SpaceNinjaSystem _ninja = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private UseDelaySystem _useDelay = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private IGameTiming _timing = default!;

    private const float ShurikenThrowSpeed = 22f;

    private const string SuitDisableDelayId = "suit_powers";
    private const float ShurikenAbilityCharge = 30f;
    private const float ShurikenProjectileSpeed = 25f;
    private const int ShurikenBurstCount = 3;

    /// <summary>
    /// Delay between each shuriken of the burst, so they fire one after another rather than all at once.
    /// </summary>
    private static readonly TimeSpan ShurikenBurstInterval = TimeSpan.FromSeconds(0.15);
    private static readonly EntProtoId ShurikenProjectile = "NinjaShurikenProjectile";

    private static readonly SoundSpecifier ShurikenThrowSound =
        new SoundPathSpecifier("/Audio/Weapons/star_hit.ogg");

    // Pending shots for in-progress bursts, fired sequentially in Update.
    private readonly List<PendingShot> _pendingShots = new();
    private struct PendingShot
    {
        public EntityUid User;
        public Vector2 Direction;
        public TimeSpan FireAt;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_pendingShots.Count == 0)
            return;

        var now = _timing.CurTime;
        for (var i = _pendingShots.Count - 1; i >= 0; i--)
        {
            var shot = _pendingShots[i];
            if (now < shot.FireAt)
                continue;

            if (Exists(shot.User))
                FireShuriken(shot.User, shot.Direction);

            _pendingShots.RemoveAt(i);
        }
    }

    #region Passive shuriken behaviour

    [SubscribeLocalEvent]
    private void OnPreventCollide(Entity<NinjaShurikenComponent> ent, ref PreventCollideEvent args)
    {
        var layer = args.OtherFixture.CollisionLayer;
        var isGlass = (layer & (int) CollisionGroup.Impassable) != 0
            && (layer & (int) CollisionGroup.Opaque) == 0;

        if (isGlass) { args.Cancelled = true; }
    }

    [SubscribeLocalEvent]
    private void OnBeforeThrow(Entity<SpaceNinjaComponent> ent, ref BeforeThrowEvent args)
    {
        if (HasComp<NinjaShurikenComponent>(args.ItemUid))
            args.ThrowSpeed = ShurikenThrowSpeed;
    }

    #endregion

    #region Volley ability

    [SubscribeLocalEvent]
    private void OnShurikenThrow(Entity<NinjaSuitComponent> ent, ref NinjaShurikenThrowEvent args)
    {
        var user = args.Performer;
        if (_cloak.TryRevealCloak(user))
            return;

        args.Handled = true;

        if (TryComp<UseDelayComponent>(ent, out var delay) &&
            _useDelay.IsDelayed((ent, delay), SuitDisableDelayId))
            return;

        if (!_ninja.TryUseCharge(user, ShurikenAbilityCharge))
        {
            _popup.PopupCursor(Loc.GetString("ninja-no-power"), user);
            return;
        }

        var baseDir = GetThrowDirection(user, args.Target);
        if (baseDir == null)
            return;

        QueueBurst(user, baseDir.Value);
    }

    /// <summary>
    /// Returns a unit vector pointing from <paramref name="user"/> to <paramref name="target"/>,
    /// or null if the two points coincide (so no direction can be derived).
    /// </summary>
    private Vector2? GetThrowDirection(EntityUid user, EntityCoordinates target)
    {
        var userMapPos = _transform.GetMapCoordinates(user);
        var targetMapPos = _transform.ToMapCoordinates(target);
        var delta = targetMapPos.Position - userMapPos.Position;

        if (delta.LengthSquared() < 0.0001f)
            return null;

        return delta.Normalized();
    }

    /// <summary>
    /// Fires the first shuriken immediately and queues the rest of the burst to fire in
    /// <see cref="Update"/> at <see cref="ShurikenBurstInterval"/> steps.
    /// </summary>
    private void QueueBurst(EntityUid user, Vector2 direction)
    {
        FireShuriken(user, direction);

        var now = _timing.CurTime;
        for (var i = 1; i < ShurikenBurstCount; i++)
        {
            _pendingShots.Add(new PendingShot
            {
                User = user,
                Direction = direction,
                FireAt = now + ShurikenBurstInterval * i,
            });
        }
    }

    private void FireShuriken(EntityUid user, Vector2 direction)
    {
        _audio.PlayPvs(ShurikenThrowSound, user);

        var shuriken = SpawnAtPosition(ShurikenProjectile, Transform(user).Coordinates);
        _guns.ShootProjectile(shuriken, direction, Vector2.Zero, user, user, ShurikenProjectileSpeed);
    }

    #endregion
}
