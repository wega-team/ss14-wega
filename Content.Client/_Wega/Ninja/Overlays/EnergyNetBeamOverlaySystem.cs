using Robust.Client.Graphics;

namespace Content.Client.Ninja.Systems;

public sealed partial class EnergyNetBeamOverlaySystem : EntitySystem
{
    [Dependency] private IOverlayManager _overlayMan = default!;
    private EnergyNetBeamOverlay _overlay = default!;

    public override void Initialize()
    {
        base.Initialize();
        _overlay = new EnergyNetBeamOverlay(EntityManager);
        _overlayMan.AddOverlay(_overlay);
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _overlayMan.RemoveOverlay(_overlay);
    }
}
