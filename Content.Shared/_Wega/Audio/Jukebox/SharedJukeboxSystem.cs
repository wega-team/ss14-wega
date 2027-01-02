using Robust.Shared.GameStates;

namespace Content.Shared.Audio.Jukebox;

public abstract partial class SharedJukeboxSystem
{
    [SubscribeLocalEvent]
    private void OnJukeboxGetState(EntityUid uid, JukeboxComponent component, ref ComponentGetStateAttemptEvent args)
    {
        if (component.AudioStream is { } audio && !Exists(audio))
            component.AudioStream = null;
    }
}
