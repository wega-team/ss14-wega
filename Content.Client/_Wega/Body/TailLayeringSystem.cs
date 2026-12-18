using Content.Shared.Body;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Utility;
using Robust.Shared.Graphics.RSI;
using Robust.Shared.Map;

namespace Content.Client.Body;

public enum TailLayerZone : byte
{
    Default,
    Behind,
}

public sealed partial class TailLayeringSystem : EntitySystem
{
    [Dependency] private IEyeManager _eye = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private VisualBodySystem _visualBody = default!;

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        var eyeRotation = _eye.CurrentEye.Rotation;
        var query = EntityQueryEnumerator<VisualBodyComponent, SpriteComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out _, out var sprite, out var xform))
        {
            if (!sprite.Visible || xform.MapID == MapId.Nullspace)
                continue;

            var current = _visualBody.GetTailZone((uid, sprite));
            if (current == null)
                continue;

            var wanted = GetWantedZone(sprite, xform, eyeRotation);
            if (current != wanted)
                _visualBody.SetTailZone((uid, sprite), wanted);
        }
    }

    private TailLayerZone GetWantedZone(SpriteComponent sprite, TransformComponent xform, Angle eyeRotation)
    {
        RsiDirection direction;
        if (sprite.EnableDirectionOverride)
        {
            direction = sprite.DirectionOverride.Convert(RsiDirectionType.Dir4);
        }
        else
        {
            var angle = (_transform.GetWorldRotation(xform) + eyeRotation).Reduced().FlipPositive();
            direction = SpriteComponent.Layer.GetDirection(RsiDirectionType.Dir4, angle);
        }

        return direction == RsiDirection.South ? TailLayerZone.Behind : TailLayerZone.Default;
    }
}
