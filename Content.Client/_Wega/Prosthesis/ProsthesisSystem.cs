using Content.Shared.Prosthesis;
using Robust.Client.GameObjects;

namespace Content.Client._Wega.Prosthesis;

public sealed partial class ProsthesisSystem : EntitySystem
{
    [Dependency] private SpriteSystem _sprite = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ProsthesisComponent, AfterAutoHandleStateEvent>(OnHandleState);
    }

    private void OnHandleState(EntityUid uid, ProsthesisComponent comp, ref AfterAutoHandleStateEvent args)
    {
        if (!TryComp<SpriteComponent>(uid, out var sprite))
            return;

        _sprite.SetColor((uid, sprite), comp.Color);
    }
}