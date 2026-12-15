using Robust.Shared.Audio;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server.Speech.Components;

[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class SecretPhraseSoundComponent : Component
{
    [DataField(required: true)]
    public List<string> Phrases = new();

    [DataField(required: true)]
    public SoundSpecifier Sound = default!;

    [DataField]
    public float Chance = 0.1f;

    [DataField]
    public TimeSpan Cooldown = TimeSpan.FromSeconds(60);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextAttempt;

    [ViewVariables]
    public List<string> NormalizedPhrases = new();
}
