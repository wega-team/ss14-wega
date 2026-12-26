using Content.Server.Beam;
using Content.Shared.Ninja;
using Content.Shared.Ninja.Components;
using Robust.Server.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Server.Ninja.Systems;

/// <summary>
/// Spawns the katana dash visuals: a green lightning beam (ninja_blink sprite) along the dash path,
/// plus phase effects at both ends oriented to the dash direction.
/// </summary>
public sealed partial class NinjaDashLightningSystem : EntitySystem
{
    [Dependency] private BeamSystem _beam = default!;
    [Dependency] private TransformSystem _transform = default!;

    private static readonly EntProtoId LightningProto = "LightningNinjaDash"; // green
    private static readonly EntProtoId PhaseOutProto = "NinjaPhaseOutEffect";
    private static readonly EntProtoId PhaseInProto = "NinjaPhaseInEffect";

    private const string BlinkState = "ninja_blink";

    #region Dash visuals

    [SubscribeLocalEvent]
    private void OnAfterDash(Entity<EnergyKatanaComponent> ent, ref AfterDashEvent args)
    {
        var destMap = _transform.ToMapCoordinates(args.Destination);
        if (destMap.MapId != args.Origin.MapId)
            return;

        SpawnBeam(args);
        SpawnPhaseEffects(args, destMap);
    }

    /// <summary>
    /// Draws a lightning beam from where the ninja vanished to where they reappeared,
    /// using the <c>ninja_blink</c> sprite state so it isn't overridden by <c>lightning_N</c>.
    /// </summary>
    private void SpawnBeam(AfterDashEvent args)
    {
        var anchor = Spawn(null, new MapCoordinates(args.Origin.Position, args.Origin.MapId));
        _beam.TryCreateBeam(anchor, args.User, LightningProto, BlinkState);
        QueueDel(anchor);
    }

    /// <summary>
    /// Spawns the phase out/in effects at the dash endpoints, both rotated to face
    /// the direction the ninja dashed (= the way they were looking).
    /// </summary>
    private void SpawnPhaseEffects(AfterDashEvent args, MapCoordinates destMap)
    {
        var delta = destMap.Position - args.Origin.Position;
        var rot = delta.LengthSquared() > 0.0001f
            ? delta.ToWorldAngle().GetCardinalDir().ToAngle()
            : Angle.Zero;

        var phaseOut = Spawn(PhaseOutProto, args.Origin);
        _transform.SetWorldRotation(phaseOut, rot);

        var phaseIn = SpawnAtPosition(PhaseInProto, args.Destination);
        _transform.SetWorldRotation(phaseIn, rot);
    }

    #endregion
}
