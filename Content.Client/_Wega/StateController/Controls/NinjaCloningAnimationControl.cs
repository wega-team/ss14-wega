using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Graphics.RSI;
using Robust.Shared.Timing;

namespace Content.Client.StateController.Controls;

/// <summary>
/// Fullscreen RSI animation for the cloning capsule. Fires <see cref="OnLoop"/> each
/// time the animation wraps to its first frame. The owning state uses it to keep the
/// ambient sound synced with the animation loop.
/// </summary>
public sealed class NinjaCloningAnimationControl : TextureRect
{
    private const string RsiPath = "/Textures/_Wega/Effects/ninjarestart.rsi";
    private const string RsiState = "ninjarestart";

    /// <summary>
    /// Duration of the initial fade-in, in seconds.
    /// </summary>
    private const float FadeInDuration = 2f;

    private readonly Texture[] _frames;
    private readonly float[] _delays;
    private int _frameIndex;
    private float _timer;
    private float _fadeElapsed;

    /// <summary>
    /// Raised each time the animation returns to frame 0.
    /// </summary>
    public event Action? OnLoop;

    public NinjaCloningAnimationControl(IResourceCache cache)
    {
        MouseFilter = MouseFilterMode.Ignore;
        Stretch = StretchMode.Scale;

        Modulate = Color.White.WithAlpha(0f);

        var rsi = cache.GetResource<RSIResource>(RsiPath).RSI;
        if (rsi.TryGetState(RsiState, out var state))
        {
            _frames = state.GetFrames(RsiDirection.South);
            _delays = state.GetDelays();
        }
        else
        {
            _frames = Array.Empty<Texture>();
            _delays = Array.Empty<float>();
        }

        if (_frames.Length > 0)
            Texture = _frames[0];
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);

        UpdateFadeIn(args.DeltaSeconds);
        UpdateAnimation(args.DeltaSeconds);
    }

    private void UpdateFadeIn(float deltaSeconds)
    {
        if (_fadeElapsed >= FadeInDuration)
            return;

        _fadeElapsed = MathF.Min(FadeInDuration, _fadeElapsed + deltaSeconds);
        var alpha = _fadeElapsed / FadeInDuration;
        Modulate = Color.White.WithAlpha(alpha);
    }

    private void UpdateAnimation(float deltaSeconds)
    {
        if (_frames.Length == 0 || _delays.Length == 0)
            return;

        _timer += deltaSeconds;
        while (_timer >= _delays[_frameIndex])
        {
            _timer -= _delays[_frameIndex];
            _frameIndex = (_frameIndex + 1) % _frames.Length;
            Texture = _frames[_frameIndex];

            if (_frameIndex == 0)
                OnLoop?.Invoke();
        }
    }
}
