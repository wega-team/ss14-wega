using System.Text;
using Content.Server.Speech.Components;
using Content.Shared.Chat;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server.Speech.EntitySystems;

public sealed partial class SecretPhraseSoundSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedAudioSystem _audio = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SecretPhraseSoundComponent, ComponentInit>(OnInit);
        SubscribeLocalEvent<SecretPhraseSoundComponent, EntitySpokeEvent>(OnEntitySpoke);
    }

    private void OnInit(Entity<SecretPhraseSoundComponent> ent, ref ComponentInit args)
    {
        ent.Comp.NormalizedPhrases.Clear();
        foreach (var phrase in ent.Comp.Phrases)
        {
            var normalized = Normalize(phrase);
            if (normalized.Length > 0)
                ent.Comp.NormalizedPhrases.Add(normalized);
        }
    }

    private void OnEntitySpoke(Entity<SecretPhraseSoundComponent> ent, ref EntitySpokeEvent args)
    {
        if (args.ObfuscatedMessage != null && args.Channel == null)
            return;

        if (_timing.CurTime < ent.Comp.NextAttempt)
            return;

        if (!ContainsPhrase(ent.Comp, Normalize(args.OriginalMessage)))
            return;

        ent.Comp.NextAttempt = _timing.CurTime + ent.Comp.Cooldown;

        if (!_random.Prob(ent.Comp.Chance))
            return;

        _audio.PlayPvs(ent.Comp.Sound, ent);
    }

    private static bool ContainsPhrase(SecretPhraseSoundComponent comp, string message)
    {
        foreach (var phrase in comp.NormalizedPhrases)
        {
            if (message.Contains(phrase))
                return true;
        }

        return false;
    }

    private static string Normalize(string text)
    {
        var builder = new StringBuilder(text.Length);
        foreach (var c in text.ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(c))
                builder.Append(c == 'ё' ? 'е' : c);
        }

        return builder.ToString();
    }
}
