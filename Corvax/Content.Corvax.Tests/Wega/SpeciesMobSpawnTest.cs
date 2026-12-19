#nullable enable
using System.Collections.Generic;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Utility;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Prototypes;

namespace Content.Corvax.Tests.Wega;

[TestOf(typeof(SpeciesPrototype))]
public sealed class SpeciesMobSpawnTest : GameTest
{
    private static readonly string[] Species = GameDataScrounger.PrototypesOfKind<SpeciesPrototype>();

    private static readonly HashSet<string> IgnoredSpecies = new()
    {
        "Horror",
    };

    [Test]
    [TestCaseSource(nameof(Species))]
    [Description("Spawns the mob prototype for a species and verifies it initializes correctly.")]
    public async Task SpawnMobForSpecies(string species)
    {
        if (IgnoredSpecies.Contains(species))
        {
            Assert.Ignore($"Species {species} is explicitly ignored by the test.");
            return;
        }

        await Server.WaitAssertion(() =>
        {
            var speciesProto = SProtoMan.Index<SpeciesPrototype>(species);

            // Skip species that don't have a spawnable mob prototype (e.g. character-setup-only species).
            if (string.IsNullOrEmpty(speciesProto.Prototype.Id))
            {
                Assert.Ignore($"Species {species} does not define a mob prototype");
                return;
            }

            var body = SSpawn(speciesProto.Prototype);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(SEntMan.EntityExists(body), Is.True, $"Failed to spawn mob for species {species}");
                Assert.That(SComp<HumanoidProfileComponent>(body).Species, Is.EqualTo(species),
                    $"Spawned mob {speciesProto.Prototype} has wrong species");
            }
        });
    }
}
