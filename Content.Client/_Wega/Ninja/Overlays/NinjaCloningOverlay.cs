using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Shared.Enums;
using Robust.Shared.Graphics.RSI;
using Robust.Shared.Timing;

namespace Content.Client.Ninja.Overlays;

/// <summary>
/// Full-screen RSI animation overlay shown while a ninja is waiting for their clone to spawn.
/// </summary>
public sealed partial class NinjaCloningOverlay : Overlay
{
    [Dependency] private IResourceCache _resourceCache = default!;

    public override OverlaySpace Space => OverlaySpace.WorldSpace;

    private const string RsiPath = "/Textures/_Wega/Effects/ninjarestart.rsi";
    private const string RsiState = "ninjarestart";

    private readonly Texture[] _frames;
    private readonly float[] _frameDelays;
    private int _frameIndex;
    private float _frameTimer;

    /// <summary>
    /// Set to true for one read whenever the animation wraps back to its first frame, letting an
    /// external system (e.g. the cloning sound) stay in sync with the animation loop.
    /// </summary>
    private bool LoopedThisFrame { get; set; }

    /// <summary>
    /// Reads and clears the <see cref="LoopedThisFrame"/> flag.
    /// </summary>
    public bool ConsumeLooped()
    {
        if (!LoopedThisFrame)
            return false;

        LoopedThisFrame = false;
        return true;
    }

    public NinjaCloningOverlay()
    {
        IoCManager.InjectDependencies(this);
        ZIndex = 200;

        var rsi = _resourceCache.GetResource<RSIResource>(RsiPath).RSI;
        if (rsi.TryGetState(RsiState, out var state))
        {
            _frames = state.GetFrames(RsiDirection.South);
            _frameDelays = state.GetDelays();
        }
        else
        {
            _frames = [];
            _frameDelays = [];
        }
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);

        if (_frames.Length == 0 || _frameDelays.Length == 0)
            return;

        _frameTimer += args.DeltaSeconds;
        while (_frameTimer >= _frameDelays[_frameIndex])
        {
            _frameTimer -= _frameDelays[_frameIndex];
            _frameIndex = (_frameIndex + 1) % _frames.Length;

            if (_frameIndex == 0) { LoopedThisFrame = true; }
        }
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (_frames.Length == 0)
            return;

        args.WorldHandle.DrawTextureRect(_frames[_frameIndex], args.WorldBounds);
    }
}
