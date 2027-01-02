using Robust.Client.Graphics;

namespace Content.Client.Ninja.Systems;

public sealed partial class ChainKunaiChainOverlaySystem : EntitySystem
{
    [Dependency] private IOverlayManager _overlayMan = default!;
    private ChainKunaiChainOverlay _overlay = default!;

    public override void Initialize()
    {
        base.Initialize();
        _overlay = new ChainKunaiChainOverlay(EntityManager);
        _overlayMan.AddOverlay(_overlay);
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _overlayMan.RemoveOverlay(_overlay);
    }
}
