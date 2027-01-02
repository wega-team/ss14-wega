using Content.Shared.Body;

namespace Content.Client.Body;

public sealed partial class VisualBodySystem
{
    /// <summary>
    /// Returns sprite layer keys for every marking currently applied to <paramref name="body"/>'s organs.
    /// Used to strip a target's markings after they were copied onto another entity via CopySprite.
    /// </summary>
    public List<string> GetAppliedMarkingLayerKeys(EntityUid body)
    {
        var keys = new List<string>();
        if (!TryComp<BodyComponent>(body, out var bodyComp) || bodyComp.Organs == null)
            return keys;

        foreach (var organ in bodyComp.Organs.ContainedEntities)
        {
            if (!TryComp<VisualOrganMarkingsComponent>(organ, out var markings))
                continue;

            foreach (var marking in markings.AppliedMarkings)
            {
                if (!_marking.TryGetMarking(marking, out var proto))
                    continue;

                foreach (var layer in proto.Sprites)
                    keys.Add(layer.GetLayerID(proto.ID));
            }
        }
        return keys;
    }

    /// <summary>
    /// Re-applies every organ's body sprite, skin color and markings for <paramref name="body"/>,
    /// rebuilding the humanoid visuals after the sprite was overwritten externally (e.g. CopySprite).
    /// </summary>
    public void RefreshBodyVisuals(EntityUid body)
    {
        if (!TryComp<BodyComponent>(body, out var bodyComp) || bodyComp.Organs == null)
            return;

        foreach (var organ in bodyComp.Organs.ContainedEntities)
        {
            if (TryComp<VisualOrganComponent>(organ, out var visual))
                ApplyVisual((organ, visual), body);

            if (TryComp<VisualOrganMarkingsComponent>(organ, out var markings))
                ApplyMarkings((organ, markings), body);
        }
    }
}
