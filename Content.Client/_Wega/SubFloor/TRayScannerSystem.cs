using Content.Shared.Ninja.Components;
using Robust.Client.GameObjects;
using Robust.Shared.Map;
using System.Numerics;

namespace Content.Client.SubFloor;

public sealed partial class TRayScannerSystem
{
    private readonly HashSet<EntityUid> _revealedNinjas = new();

    private void UpdateNinjaReveal(EntityUid? player, MapId playerMap, Vector2 playerPos, float range, bool canSee)
    {
        var prevRevealed = new HashSet<EntityUid>(_revealedNinjas);
        _revealedNinjas.Clear();

        if (canSee && range > 0f)
        {
            var query = EntityQueryEnumerator<NinjaCloakActiveComponent, SpriteComponent, TransformComponent>();
            while (query.MoveNext(out var uid, out _, out var sprite, out var xform))
            {
                if (uid == player)
                    continue;

                if (xform.MapID != playerMap)
                    continue;

                var pos = _transform.GetWorldPosition(xform);
                if ((pos - playerPos).Length() > range)
                    continue;

                _sprite.SetColor((uid, sprite), Color.OrangeRed.WithAlpha(0.6f));
                _revealedNinjas.Add(uid);
            }
        }

        // Restore transparency for ninjas that left the scan zone
        foreach (var uid in prevRevealed)
        {
            if (_revealedNinjas.Contains(uid))
                continue;

            if (HasComp<NinjaCloakActiveComponent>(uid) && TryComp<SpriteComponent>(uid, out var sprite))
                _sprite.SetColor((uid, sprite), Color.Transparent);
        }
    }
}
