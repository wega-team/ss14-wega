using Content.Client.StateController.Controls;
using Robust.Client.Audio;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Audio;
using Robust.Shared.Player;

namespace Content.Client.StateController.States;

/// <summary>
/// Fullscreen animation and looping ambient sound shown while the local player waits
/// for their ninja clone to spawn. Rendered as a UI control on top of an empty screen.
/// </summary>
public sealed class NinjaCloningState : EmptyState
{
    private AudioSystem _audio = default!;
    private NinjaCloningAnimationControl? _animation;

    private static readonly SoundSpecifier CapsuleSound = new SoundPathSpecifier(
        "/Audio/_Wega/Effects/ha.ogg",
        AudioParams.Default.WithVolume(-10f));

    protected override void OnStartup()
    {
        _audio = EntityManager.GetEntitySystem<AudioSystem>();

        _animation = new NinjaCloningAnimationControl(ResCache);
        _animation.OnLoop += PlayLoopSound;

        Ui.StateRoot.AddChild(_animation);
        LayoutContainer.SetAnchorPreset(_animation, LayoutContainer.LayoutPreset.Wide);

        PlayLoopSound();
    }

    protected override void OnShutdown()
    {
        if (_animation == null)
            return;

        _animation.OnLoop -= PlayLoopSound;
        _animation.Orphan();
        _animation = null;
    }

    private void PlayLoopSound()
    {
        _audio.PlayGlobal(CapsuleSound, Filter.Local(), false);
    }
}
