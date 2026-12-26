using Content.Shared.Chat.Prototypes;
using Content.Shared.Speech.Components;
using Robust.Shared.Prototypes;

namespace Content.Shared.Speech.EntitySystems;

public sealed partial class VocalSystem
{
    public void SetEmoteSounds(Entity<VocalComponent> ent,
        ProtoId<EmoteSoundsPrototype>? sounds,
        ProtoId<EmotePrototype> scream)
    {
        ent.Comp.EmoteSounds = sounds;
        ent.Comp.ScreamId = scream;
        Dirty(ent);
    }
}
