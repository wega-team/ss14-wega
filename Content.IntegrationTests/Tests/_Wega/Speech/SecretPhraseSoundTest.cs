#nullable enable
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server.Chat.Systems;
using Content.Server.Speech.Components;
using Content.Server.Speech.EntitySystems;
using Content.Shared.Chat;
using Robust.Shared.Audio.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Timing;

namespace Content.IntegrationTests.Tests.Speech;

[TestOf(typeof(SecretPhraseSoundSystem))]
public sealed class SecretPhraseSoundTest : GameTest
{
    private const string Vulpkanin = "MobVulpkanin";
    private const string Human = "MobHuman";
    private const string EmptyPhraseVulpkanin = "SecretPhraseSoundTestEmptyPhrase";
    private const string SoundFile = "vulp_barkfart.ogg";

    [TestPrototypes]
    private const string Prototypes = $@"
- type: entity
  parent: {Vulpkanin}
  id: {EmptyPhraseVulpkanin}
  components:
  - type: SecretPhraseSound
    phrases: [ ""!!!"" ]
    sound:
      path: /Audio/_Wega/Voice/Fulpakin/{SoundFile}
    chance: 1
";

    [SidedDependency(Side.Server)] private ChatSystem _chat = default!;
    [SidedDependency(Side.Server)] private IGameTiming _timing = default!;

    [Test]
    public async Task OnlyVulpkaninHasSecretPhrase()
    {
        var map = await CreateTestMap();

        await Server.WaitAssertion(() =>
        {
            var vulp = SSpawnAtPosition(Vulpkanin, map.GridCoords);
            var human = SSpawnAtPosition(Human, map.GridCoords);

            Assert.That(SEntMan.HasComponent<SecretPhraseSoundComponent>(vulp), Is.True);
            Assert.That(SEntMan.HasComponent<SecretPhraseSoundComponent>(human), Is.False);
        });
    }

    [Test]
    public async Task PhraseVariantPlaysSoundAndStartsCooldown()
    {
        var vulp = await SpawnVulpkanin(1f);
        var before = await CountSounds();

        await Say(vulp, "Ну всё, эш бРук!");

        Assert.That(await CountSounds(), Is.EqualTo(before + 1));
        await Server.WaitAssertion(() =>
            Assert.That(vulp.Comp.NextAttempt, Is.GreaterThan(_timing.CurTime)));
    }

    [Test]
    public async Task CooldownBlocksRepeat()
    {
        var vulp = await SpawnVulpkanin(1f);
        var before = await CountSounds();

        await Say(vulp, "эш брук");
        await Say(vulp, "ЭШ-БРУК");

        Assert.That(await CountSounds(), Is.EqualTo(before + 1));
    }

    [Test]
    public async Task OtherSpeechAndWhisperAreIgnored()
    {
        var vulp = await SpawnVulpkanin(1f);
        var before = await CountSounds();

        await Say(vulp, "эш, просто эш");
        await Say(vulp, "эш брук", InGameICChatType.Whisper);

        Assert.That(await CountSounds(), Is.EqualTo(before));
        await Server.WaitAssertion(() =>
            Assert.That(vulp.Comp.NextAttempt, Is.EqualTo(TimeSpan.Zero)));
    }

    [Test]
    public async Task RadioCounts()
    {
        var vulp = await SpawnVulpkanin(1f);
        var before = await CountSounds();

        await Say(vulp, ";эш брук");

        Assert.That(await CountSounds(), Is.EqualTo(before + 1));
    }

    [Test]
    public async Task EmptyPhraseNeverMatches()
    {
        var vulp = await SpawnVulpkanin(1f, EmptyPhraseVulpkanin);
        var before = await CountSounds();

        await Say(vulp, "что угодно");

        Assert.That(await CountSounds(), Is.EqualTo(before));
        await Server.WaitAssertion(() =>
            Assert.That(vulp.Comp.NextAttempt, Is.EqualTo(TimeSpan.Zero)));
    }

    [Test]
    public async Task FailedRollStillStartsCooldown()
    {
        var vulp = await SpawnVulpkanin(0f);
        var before = await CountSounds();

        await Say(vulp, "эш брук");

        Assert.That(await CountSounds(), Is.EqualTo(before));
        await Server.WaitAssertion(() =>
            Assert.That(vulp.Comp.NextAttempt, Is.GreaterThan(_timing.CurTime)));
    }

    private async Task<Entity<SecretPhraseSoundComponent>> SpawnVulpkanin(float chance, string prototype = Vulpkanin)
    {
        var map = await CreateTestMap();
        Entity<SecretPhraseSoundComponent> vulp = default;

        await Server.WaitPost(() =>
        {
            vulp = SEntity<SecretPhraseSoundComponent>(SSpawnAtPosition(prototype, map.GridCoords));
            vulp.Comp.Chance = chance;
        });

        return vulp;
    }

    private async Task Say(EntityUid uid, string message, InGameICChatType type = InGameICChatType.Speak)
    {
        await Server.WaitPost(() => _chat.TrySendInGameICMessage(uid, message, type, hideChat: true));
        await RunTicksSync(1);
    }

    private async Task<int> CountSounds()
    {
        var count = 0;

        await Server.WaitPost(() =>
        {
            var query = SEntMan.EntityQueryEnumerator<AudioComponent>();
            while (query.MoveNext(out var audio))
            {
                var fileName = audio.FileName;
                if (fileName.EndsWith(SoundFile))
                    count++;
            }
        });

        return count;
    }
}
