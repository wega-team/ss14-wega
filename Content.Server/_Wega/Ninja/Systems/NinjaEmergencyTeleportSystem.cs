using Content.Shared.Maps;
using Content.Shared.Ninja.Components;
using Content.Shared.Physics;
using Content.Shared.Popups;
using Content.Shared.Timing.Components;
using Content.Shared.Timing.Systems;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Physics.Components;
using Robust.Shared.Random;
using System.Numerics;

namespace Content.Server.Ninja.Systems;

public sealed partial class NinjaEmergencyTeleportSystem : EntitySystem
{
    [Dependency] private NinjaCloakSystem _cloak = default!;
    [Dependency] private SpaceNinjaSystem _ninja = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private TurfSystem _turf = default!;
    [Dependency] private UseDelaySystem _useDelay = default!;
    [Dependency] private SharedAudioSystem _audio = default!;

    private const float EmergencyTeleportCharge = 150f;
    private const string SuitDisableDelayId = "suit_powers";

    /// <summary>
    /// Inner and outer radius (in tiles) of the random teleport ring.
    /// </summary>
    private static readonly Vector2 TeleportRadius = new(0.5f, 15f);

    private static readonly SoundSpecifier TeleportSound =
        new SoundPathSpecifier("/Audio/Effects/teleport_arrival.ogg");

    #region Emergency teleport

    [SubscribeLocalEvent]
    private void OnEmergencyTeleport(Entity<NinjaSuitComponent> ent, ref NinjaEmergencyTeleportEvent args)
    {
        var user = args.Performer;
        if (_cloak.TryRevealCloak(user))
            return;

        args.Handled = true;

        if (TryComp<UseDelayComponent>(ent, out var delay) &&
            _useDelay.IsDelayed((ent, delay), SuitDisableDelayId))
            return;

        if (!_ninja.TryUseCharge(user, EmergencyTeleportCharge))
        {
            _popup.PopupEntity(Loc.GetString("ninja-no-power"), user, user);
            return;
        }

        var coords = SelectRandomTileInRange(user, TeleportRadius);
        if (coords == null)
            return;

        _audio.PlayPvs(TeleportSound, user);
        _transform.SetCoordinates(user, coords.Value);
    }

    #endregion

    #region Tile selection

    /// <summary>
    /// Returns a random valid (non-space, non-blocked) tile within the ring between
    /// <paramref name="radius"/>.X and .Y, or null if no tile was found in <paramref name="tries"/> attempts.
    /// </summary>
    private EntityCoordinates? SelectRandomTileInRange(EntityUid uid, Vector2 radius, int tries = 40)
    {
        if (!TryComp<PhysicsComponent>(uid, out var physics))
            return null;

        var userCoords = Transform(uid).Coordinates;
        var collisionMask = (CollisionGroup) physics.CollisionMask;

        for (var i = 0; i < tries; i++)
        {
            // Sample a distance inside the ring, biased towards the centre via sqrt
            // and shrinking with each attempt so late tries hug the inner radius.
            var falloff = 1f - (float) i / tries;
            var distance = (radius.Y - radius.X) * MathF.Sqrt(_random.NextFloat()) * falloff + radius.X;

            var candidate = userCoords.Offset(_random.NextAngle().ToVec() * distance);

            if (!_turf.TryGetTileRef(candidate, out var tileRef)
                || _turf.IsSpace(tileRef.Value)
                || _turf.IsTileBlocked(tileRef.Value, collisionMask))
                continue;

            return candidate;
        }

        return null;
    }

    #endregion
}
