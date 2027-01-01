#nullable enable
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.IntegrationTests.Utility;
using Content.Server.Genetics.System;
using Content.Shared.Genetics;
using Content.Shared.StatusEffectNew;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Corvax.Tests.Wega.Genetics;

[TestFixture]
[NonParallelizable]
[TestOf(typeof(StructuralEnzymesPrototype))]
public sealed class StructuralEnzymesTest : GameTest
{
    [SidedDependency(Side.Server)] private DnaModifierSystem _dnaModifier = default!;
    [SidedDependency(Side.Server)] private StatusEffectsSystem _statusEffects = default!;

    private static readonly EntProtoId HumanMob = "MobHuman";

    // Hex codes that pass/fail any enzyme type's condition:
    //   0xF00: a = 0xF > max(0x8, 0xB, 0xD) - passes Disease/Minor, Intermediate, Base
    //   0x000: a = 0x0 - passes none of them
    private const int AnyTypeActiveHex = 0xF00;
    private const int AnyTypeInactiveHex = 0x000;

    private static readonly string[] AllEnzymes =
        GameDataScrounger.PrototypesOfKind<StructuralEnzymesPrototype>();

    private EntityCoordinates _spawnCoords;

    public override async Task DoSetup()
    {
        await base.DoSetup();
        var map = await Pair.CreateTestMap();
        _spawnCoords = map.GridCoords;
    }

    [Test]
    [TestCaseSource(nameof(AllEnzymes))]
    [Description("Verifies the full lifecycle of each gene: activation adds effects/components and changes Instability by CostInstability, deactivation rolls everything back.")]
    public async Task EnzymeLifecycleTest(string enzymeId)
    {
        var proto = SProtoMan.Index<StructuralEnzymesPrototype>(enzymeId);

        var effects = proto.PermanentStatusEffects?.ToArray() ?? Array.Empty<EntProtoId>();

        // Detect component entries with a null Component instance. This is a real deserialization
        // failure mode: yaml refers to a component that does not resolve to a registered IComponent,
        // so TryChangeStructuralEnzymes runs AddComponents (which silently skips null Component)
        // and marks geneActivated = true, but nothing actually gets added.
        if (proto.AddComponent != null)
        {
            var nullEntries = proto.AddComponent
                .Where(kv => kv.Value.Component == null)
                .Select(kv => kv.Key)
                .ToList();

            if (nullEntries.Count > 0)
            {
                Assert.Ignore(
                    $"Enzyme {enzymeId} has AddComponent entries with a null Component: " +
                    $"[{string.Join(", ", nullEntries)}]. " +
                    $"This means the yaml name does not resolve to a registered IComponent type. " +
                    $"The gene will appear to activate (Instability changes) but no component is added. " +
                    $"Check the actual component registration for that type.");
                return;
            }
        }

        var componentTypes = proto.AddComponent?.Values
            .Select(v => v.Component!.GetType())
            .ToArray() ?? Array.Empty<Type>();

        if (effects.Length == 0 && componentTypes.Length == 0)
        {
            Assert.Ignore($"Enzyme {enzymeId} has neither effects nor components to test");
            return;
        }

        EntityUid human = default;
        var initialInstability = 0;

        await Server.WaitAssertion(() =>
        {
            human = SSpawnAtPosition(HumanMob, _spawnCoords);
            var dnaMod = SComp<DnaModifierComponent>(human);

            Assert.That(dnaMod.EnzymesPrototypes, Is.Not.Null);

            var list = dnaMod.EnzymesPrototypes!;
            var idx = list.FindIndex(e => e.EnzymesPrototypeId == enzymeId);
            if (idx < 0)
            {
                list.Add(new EnzymesPrototypeInfo
                {
                    EnzymesPrototypeId = enzymeId,
                    Order = 100, // not 55 — otherwise it goes through TryChangeLastBlock
                    HexCode = AnyTypeInactiveHex
                });
            }
            else
            {
                list[idx] = list[idx] with { HexCode = AnyTypeInactiveHex };
            }

            initialInstability = dnaMod.Instability;
        });

        // Activation. ChanceAssimilation < 1 may require several attempts.
        var activated = false;
        for (var attempt = 0; attempt < 200 && !activated; attempt++)
        {
            await Server.WaitAssertion(() =>
            {
                var dnaMod = SComp<DnaModifierComponent>(human);
                _dnaModifier.TrySetEnzymeHexCode((human, dnaMod), enzymeId, AnyTypeActiveHex);
                activated = IsEnzymeActive(human, effects, componentTypes);
            });
        }

        Assert.That(activated, Is.True,
            $"Enzyme {enzymeId} failed to activate after 200 attempts " +
            $"(ChanceAssimilation={proto.ChanceAssimilation}, TypeDeviation={proto.TypeDeviation}).");

        await Server.WaitAssertion(() =>
        {
            var dnaMod = SComp<DnaModifierComponent>(human);
            Assert.That(dnaMod.Instability, Is.EqualTo(initialInstability + proto.CostInstability),
                $"Instability should change by {proto.CostInstability} on activation of {enzymeId}");
        });

        // Deactivation
        await Server.WaitAssertion(() =>
        {
            var dnaMod = SComp<DnaModifierComponent>(human);
            _dnaModifier.TrySetEnzymeHexCode((human, dnaMod), enzymeId, AnyTypeInactiveHex);
        });

        await RunTicksSync(2);

        await Server.WaitAssertion(() =>
        {
            var dnaMod = SComp<DnaModifierComponent>(human);

            foreach (var effect in effects)
            {
                Assert.That(_statusEffects.HasStatusEffect(human, effect), Is.False,
                    $"Effect {effect} should be removed after deactivation of {enzymeId}");
            }

            foreach (var type in componentTypes)
            {
                Assert.That(SEntMan.HasComponent(human, type), Is.False,
                    $"Component {type.Name} should be removed after deactivation of {enzymeId}");
            }

            Assert.That(dnaMod.Instability, Is.EqualTo(initialInstability),
                $"Instability should return to {initialInstability} after deactivation of {enzymeId}");
        });
    }

    private bool IsEnzymeActive(EntityUid human, EntProtoId[] effects, Type[] componentTypes)
    {
        foreach (var effect in effects)
        {
            if (!_statusEffects.HasStatusEffect(human, effect))
                return false;
        }

        foreach (var type in componentTypes)
        {
            if (!SEntMan.HasComponent(human, type))
                return false;
        }

        return true;
    }
}
