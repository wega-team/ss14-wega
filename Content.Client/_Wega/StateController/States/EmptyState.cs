using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.State;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.CustomControls;

namespace Content.Client.StateController.States;

/// <summary>
/// Abstract base state with an empty screen and no HUD. Subclasses render their own
/// content on top (animations, cutscenes, etc). World rendering is disabled for the
/// lifetime of the state and restored on shutdown.
/// </summary>
public abstract partial class EmptyState : State
{
    [Dependency] protected IResourceCache ResCache = default!;
    [Dependency] protected IEntitySystemManager EntityManager = default!;

    [Dependency] protected IUserInterfaceManager Ui = default!;
    [Dependency] protected IEyeManager EyeMan = default!;

    private IViewportControl? _previousMainViewport;

    protected override void Startup()
    {
        IoCManager.InjectDependencies(this);

        _previousMainViewport = EyeMan.MainViewport;
        EyeMan.MainViewport = Ui.MainViewport;

        OnStartup();
    }

    protected override void Shutdown()
    {
        OnShutdown();

        EyeMan.MainViewport = _previousMainViewport ?? Ui.MainViewport;
        _previousMainViewport = null;
    }

    /// <summary>
    /// Subclass hook called after the empty state has taken over the viewport.
    /// </summary>
    protected virtual void OnStartup() { }

    /// <summary>
    /// Subclass hook called before the previous viewport is restored.
    /// </summary>
    protected virtual void OnShutdown() { }
}
