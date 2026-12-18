using Content.Shared.Body;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Markings;
using Robust.Client.GameObjects;

namespace Content.Client.Body;

public sealed partial class VisualBodySystem
{
    private const string TailDefaultAnchor = "mask";

    private static readonly HumanoidVisualLayers[] TailLayers =
    [
        HumanoidVisualLayers.Tail,
        HumanoidVisualLayers.TailOverlay,
    ];

    public TailLayerZone? GetTailZone(Entity<SpriteComponent?> body)
    {
        if (!_sprite.LayerMapTryGet(body, HumanoidVisualLayers.Tail, out var tail, false))
            return null;

        if (_sprite.LayerMapTryGet(body, HumanoidVisualLayers.Chest, out var chest, false) && tail < chest)
            return TailLayerZone.Behind;

        return TailLayerZone.Default;
    }

    public bool SetTailZone(Entity<SpriteComponent?> body, TailLayerZone zone)
    {
        if (!Resolve(body, ref body.Comp, false) || !TryGetTailAnchor(body, zone, out _))
            return false;

        var tailMarkings = new List<(Entity<VisualOrganMarkingsComponent> Organ, Marking Marking, MarkingPrototype Proto)>();
        var animationTimes = new Dictionary<string, float>();

        if (TryComp<BodyComponent>(body, out var bodyComp) && bodyComp.Organs != null)
        {
            foreach (var organ in bodyComp.Organs.ContainedEntities)
            {
                if (!TryComp<VisualOrganMarkingsComponent>(organ, out var markings))
                    continue;

                foreach (var marking in markings.AppliedMarkings)
                {
                    if (!_marking.TryGetMarking(marking, out var proto) || Array.IndexOf(TailLayers, proto.BodyPart) < 0)
                        continue;

                    tailMarkings.Add(((organ, markings), marking, proto));
                    foreach (var layerData in proto.Sprites)
                    {
                        var layerId = layerData.GetLayerID(proto.ID);
                        if (_sprite.TryGetLayer(body, layerId, out var layer, false))
                            animationTimes[layerId] = layer.AnimationTime;
                    }
                }
            }
        }

        foreach (var (_, _, proto) in tailMarkings)
        {
            RemoveMarkingSpriteLayers(body, proto);
        }

        var moved = MoveTailBookmarks(body, zone);

        foreach (var (organ, marking, proto) in tailMarkings)
        {
            if (!_sprite.LayerMapTryGet(body, proto.BodyPart, out var baseIndex, false))
                continue;

            organ.Comp.MarkingsDisplacement.TryGetValue(proto.BodyPart, out var displacement);
            ApplyMarkingLayers(body, baseIndex, marking, proto, displacement);
        }

        foreach (var (layerId, time) in animationTimes)
        {
            if (_sprite.LayerExists(body, layerId))
                _sprite.LayerSetAnimationTime(body, layerId, time);
        }

        return moved;
    }

    private bool MoveTailBookmarks(Entity<SpriteComponent?> body, TailLayerZone zone)
    {
        var removed = new List<(HumanoidVisualLayers Key, int Index, SpriteComponent.Layer Layer)>();
        foreach (var key in TailLayers)
        {
            if (_sprite.LayerMapTryGet(body, key, out var index, false)
                && _sprite.RemoveLayer(body, index, out var layer, false))
                removed.Add((key, index, layer));
        }

        if (removed.Count == 0)
            return false;

        if (!TryGetTailAnchor(body, zone, out var anchor))
        {
            for (var i = removed.Count - 1; i >= 0; i--)
            {
                var index = _sprite.AddLayer(body, removed[i].Layer, removed[i].Index);
                _sprite.LayerMapSet(body, removed[i].Key, index);
            }

            return false;
        }

        for (var i = 0; i < removed.Count; i++)
        {
            var index = _sprite.AddLayer(body, removed[i].Layer, anchor + i);
            _sprite.LayerMapSet(body, removed[i].Key, index);
        }

        return true;
    }

    private bool TryGetTailAnchor(Entity<SpriteComponent?> body, TailLayerZone zone, out int index)
    {
        return zone switch
        {
            TailLayerZone.Behind => _sprite.LayerMapTryGet(body, HumanoidVisualLayers.Chest, out index, false),
            _ => _sprite.LayerMapTryGet(body, TailDefaultAnchor, out index, false),
        };
    }
}
