using Content.Shared.Ninja.Components;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Player;

namespace Content.Client._Wega.Ninja.UI;

public sealed partial class NinjaEnergyDisplaySystem : EntitySystem
{
    [Dependency] private IOverlayManager _overlayManager = default!;
    [Dependency] private IPlayerManager _player = default!;

    private NinjaEnergyDisplayOverlay _overlay = default!;

    public override void Initialize()
    {
        base.Initialize();

        _overlay = new();

        SubscribeLocalEvent<SpaceNinjaComponent, ComponentInit>(OnInit);
        SubscribeLocalEvent<SpaceNinjaComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<SpaceNinjaComponent, LocalPlayerAttachedEvent>(OnPlayerAttached);
        SubscribeLocalEvent<SpaceNinjaComponent, LocalPlayerDetachedEvent>(OnPlayerDetached);
    }

    private void OnInit(Entity<SpaceNinjaComponent> ent, ref ComponentInit args)
    {
        if (_player.LocalEntity == ent.Owner)
            _overlayManager.AddOverlay(_overlay);
    }

    private void OnShutdown(Entity<SpaceNinjaComponent> ent, ref ComponentShutdown args)
    {
        if (_player.LocalEntity == ent.Owner)
            _overlayManager.RemoveOverlay(_overlay);
    }

    private void OnPlayerAttached(Entity<SpaceNinjaComponent> ent, ref LocalPlayerAttachedEvent args)
    {
        _overlayManager.AddOverlay(_overlay);
    }

    private void OnPlayerDetached(Entity<SpaceNinjaComponent> ent, ref LocalPlayerDetachedEvent args)
    {
        _overlayManager.RemoveOverlay(_overlay);
    }
}
