#nullable enable
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server.Genetics.System;
using Content.Shared.Genetics;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Preferences;
using Content.Shared.Roles;
using Content.Shared.Station.Systems;
using Content.Shared.StatusEffectNew;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Corvax.Tests.Wega.Genetics;

[TestFixture]
public sealed class GeneticsTest : GameTest
{
    [SidedDependency(Side.Server)] private DnaModifierSystem _dnaModifier = default!;
    [SidedDependency(Side.Server)] private StatusEffectsSystem _statusEffects = default!;
    [SidedDependency(Side.Server)] private StationSpawningSystem _stationSpawning = default!;

    private static readonly EntProtoId HumanMob = "MobHuman";
    private static readonly ProtoId<JobPrototype> ClownJob = "Clown";
    private static readonly ProtoId<SpeciesPrototype> Species = "Human";

    private static readonly ProtoId<StructuralEnzymesPrototype> ColdResistanceGene = "GeneticsColdResistanceIntermediate";
    private static readonly ProtoId<StructuralEnzymesPrototype> ClumsinessGene = "GeneticsClumsinessDisease";

    private static readonly EntProtoId ClumsinessEffect = "StatusEffectClumsyClown";
    private static readonly EntProtoId PressureImmunityEffect = "StatusEffectPressureImmunity";

    private const int IntermediateActiveHex = 0xE00;
    private const int IntermediateInactiveHex = 0x000;
    private const int DiseaseActiveHex = 0x802;
    private const int DiseaseInactiveHex = 0x000;

    private EntityCoordinates _spawnCoords;

    public override async Task DoSetup()
    {
        await base.DoSetup();
        var map = await Pair.CreateTestMap();
        _spawnCoords = map.GridCoords;
    }

    [Test]
    [Description("Verifies that DnaModifierComponent is initialized correctly when a humanoid is spawned.")]
    public async Task HumanoidHasInitializedGenetics()
    {
        await Server.WaitAssertion(() =>
        {
            var human = SSpawnAtPosition(HumanMob, _spawnCoords);
            var dnaMod = SComp<DnaModifierComponent>(human);

            Assert.That(dnaMod.UniqueIdentifiers, Is.Not.Null);
            Assert.That(dnaMod.EnzymesPrototypes, Is.Not.Null.And.Not.Empty);
            Assert.That(dnaMod.Instability, Is.GreaterThanOrEqualTo(0));
        });
    }

    [Test]
    [Description("A clown spawned with the Clown job has an active Clumsiness gene and the StatusEffectClumsyClown effect.")]
    public async Task ClownHasClumsinessGeneActive()
    {
        var clown = await SpawnClown();

        await Server.WaitAssertion(() =>
        {
            var dnaMod = SComp<DnaModifierComponent>(clown);

            Assert.That(_statusEffects.HasStatusEffect(clown, ClumsinessEffect), Is.True,
                "Clown should start with StatusEffectClumsyClown");

            var enzyme = dnaMod.EnzymesPrototypes!
                .First(e => e.EnzymesPrototypeId == ClumsinessGene);

            var a = (enzyme.HexCode >> 8) & 0xF;
            var c = enzyme.HexCode & 0xF;
            Assert.That(a, Is.GreaterThanOrEqualTo(8));
            Assert.That(c, Is.GreaterThanOrEqualTo(2));

            var proto = SProtoMan.Index(ClumsinessGene);
            Assert.That(dnaMod.Instability, Is.GreaterThanOrEqualTo(proto.CostInstability));
        });
    }

    [Test]
    [Description("Activating an intermediate gene increases Instability by exactly its cost; re-applying does not stack.")]
    public async Task ActivatingIntermediateGeneIncreasesInstabilityOnce()
    {
        await Server.WaitAssertion(() =>
        {
            var human = SSpawnAtPosition(HumanMob, _spawnCoords);
            var dnaMod = SComp<DnaModifierComponent>(human);
            var proto = SProtoMan.Index(ColdResistanceGene);

            var initialInstability = dnaMod.Instability;

            _dnaModifier.TrySetEnzymeHexCode((human, dnaMod), ColdResistanceGene, IntermediateActiveHex);

            var afterFirst = dnaMod.Instability;
            Assert.That(afterFirst, Is.EqualTo(initialInstability + proto.CostInstability));

            _dnaModifier.TrySetEnzymeHexCode((human, dnaMod), ColdResistanceGene, IntermediateActiveHex);

            Assert.That(dnaMod.Instability, Is.EqualTo(afterFirst));
        });
    }

    [Test]
    [Description("Deactivating a gene decreases Instability by its cost and removes the permanent effect.")]
    public async Task DeactivatingGeneDecreasesInstabilityAndRemovesEffect()
    {
        EntityUid human = default;

        await Server.WaitAssertion(() =>
        {
            human = SSpawnAtPosition(HumanMob, _spawnCoords);
            var dnaMod = SComp<DnaModifierComponent>(human);
            var proto = SProtoMan.Index(ColdResistanceGene);

            _dnaModifier.TrySetEnzymeHexCode((human, dnaMod), ColdResistanceGene, IntermediateActiveHex);
            var activatedInstability = dnaMod.Instability;

            Assert.That(_statusEffects.HasStatusEffect(human, PressureImmunityEffect), Is.True);

            _dnaModifier.TrySetEnzymeHexCode((human, dnaMod), ColdResistanceGene, IntermediateInactiveHex);

            Assert.That(dnaMod.Instability, Is.EqualTo(activatedInstability - proto.CostInstability));
        });

        await RunTicksSync(2);

        await Server.WaitAssertion(() =>
        {
            Assert.That(_statusEffects.HasStatusEffect(human, PressureImmunityEffect), Is.False);
        });
    }

    [Test]
    [Description("A gene's permanent effects are added on activation and removed on deactivation.")]
    public async Task PermanentEffectIsAddedAndRemovedWithGene()
    {
        EntityUid human = default;

        await Server.WaitAssertion(() =>
        {
            human = SSpawnAtPosition(HumanMob, _spawnCoords);
            var dnaMod = SComp<DnaModifierComponent>(human);

            Assert.That(_statusEffects.HasStatusEffect(human, ClumsinessEffect), Is.False);

            _dnaModifier.TrySetEnzymeHexCode((human, dnaMod), ClumsinessGene, DiseaseActiveHex);
            Assert.That(_statusEffects.HasStatusEffect(human, ClumsinessEffect), Is.True);

            _dnaModifier.TrySetEnzymeHexCode((human, dnaMod), ClumsinessGene, DiseaseInactiveHex);
        });

        await RunTicksSync(2);

        await Server.WaitAssertion(() =>
        {
            Assert.That(_statusEffects.HasStatusEffect(human, ClumsinessEffect), Is.False);
        });
    }

    [Test]
    [Description("An effect present on the entity before genetics init (clown) is not removed on gene deactivation.")]
    public async Task InitialPermanentEffectIsProtectedFromRemoval()
    {
        var clown = await SpawnClown();

        await Server.WaitAssertion(() =>
        {
            var dnaMod = SComp<DnaModifierComponent>(clown);

            Assert.That(_statusEffects.HasStatusEffect(clown, ClumsinessEffect), Is.True);

            _dnaModifier.TrySetEnzymeHexCode((clown, dnaMod), ClumsinessGene, DiseaseInactiveHex);

            Assert.That(_statusEffects.HasStatusEffect(clown, ClumsinessEffect), Is.True);
        });
    }

    private async Task<EntityUid> SpawnClown()
    {
        EntityUid clown = default;

        await Server.WaitPost(() =>
        {
            var profile = HumanoidCharacterProfile.DefaultWithSpecies(Species);
            clown = _stationSpawning.SpawnPlayerMob(_spawnCoords, ClownJob, profile, station: null);
        });

        await RunTicksSync(2);
        return clown;
    }
}
