#nullable enable
using System.Collections.Generic;
using System.Linq;
using Content.Client.Body;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.IntegrationTests.Tests.Interaction;
using Content.Shared.Body;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Markings;
using Robust.Client.GameObjects;
using Robust.Shared.GameObjects;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests.Body;

[TestOf(typeof(TailLayeringSystem))]
public sealed class TailLayeringTest : InteractionTest
{
    protected override string PlayerPrototype => "MobVulpkanin";
    private static readonly ProtoId<MarkingPrototype> TailMarking = "VulpTailVulp";

    [SidedDependency(Side.Server)] private SharedVisualBodySystem _sVisualBody = default!;
    [SidedDependency(Side.Server)] private SharedTransformSystem _sTransform = default!;
    [SidedDependency(Side.Client)] private SpriteSystem _cSprite = default!;
    [SidedDependency(Side.Client)] private IPrototypeManager _cProto = default!;

    [Test]
    public async Task SouthPutsTailBehindBody()
    {
        await AddTail();
        await Face(Angle.Zero);

        await Client.WaitAssertion(() =>
        {
            var tail = Index(HumanoidVisualLayers.Tail);
            Assert.That(tail, Is.LessThan(Index(HumanoidVisualLayers.Chest)));
            AssertMarkingsBetween(tail, Index(HumanoidVisualLayers.Chest));
        });
    }

    [Test]
    public async Task NorthKeepsOriginalOrder()
    {
        await AddTail();
        await Face(Angle.FromDegrees(180));

        await Client.WaitAssertion(() =>
        {
            var tail = Index(HumanoidVisualLayers.Tail);
            Assert.That(tail, Is.GreaterThan(Index("suitstorage")));
            Assert.That(tail, Is.LessThan(Index("mask")));
            AssertMarkingsBetween(tail, Index("mask"));
        });
    }

    [Test]
    public async Task SideKeepsOriginalOrder()
    {
        await AddTail();
        await Face(Angle.FromDegrees(90));

        await Client.WaitAssertion(() =>
        {
            var tail = Index(HumanoidVisualLayers.Tail);
            Assert.That(tail, Is.GreaterThan(Index("suitstorage")));
            Assert.That(tail, Is.LessThan(Index("mask")));
            AssertMarkingsBetween(tail, Index("mask"));
        });
    }

    [Test]
    public async Task MarkingsAppliedWhileFacingSouthStayBehind()
    {
        await Face(Angle.Zero);
        await AddTail();

        await Client.WaitAssertion(() =>
        {
            var tail = Index(HumanoidVisualLayers.Tail);
            Assert.That(tail, Is.LessThan(Index(HumanoidVisualLayers.Chest)));
            AssertMarkingsBetween(tail, Index(HumanoidVisualLayers.Chest));
        });
    }

    [Test]
    public async Task RepeatedTurnsKeepLayers()
    {
        await AddTail();
        await Face(Angle.FromDegrees(180));

        var count = 0;
        await Client.WaitPost(() => count = CSprite().Comp.AllLayers.Count());

        for (var i = 0; i < 10; i++)
        {
            foreach (var degrees in new[] { 0, 90, 180, 270 })
            {
                await Face(Angle.FromDegrees(degrees));
            }
        }

        await Face(Angle.FromDegrees(180));

        await Client.WaitAssertion(() =>
        {
            Assert.That(CSprite().Comp.AllLayers.Count(), Is.EqualTo(count));
            var tail = Index(HumanoidVisualLayers.Tail);
            Assert.That(tail, Is.GreaterThan(Index("suitstorage")));
            AssertMarkingsBetween(tail, Index("mask"));
        });
    }

    private async Task AddTail()
    {
        await Server.WaitPost(() =>
        {
            _sVisualBody.ApplyMarkings(SPlayer, new()
            {
                ["Torso"] = new()
                {
                    [HumanoidVisualLayers.Tail] = [new(TailMarking, 2)],
                },
            });
        });

        await RunTicks(5);
    }

    private async Task Face(Angle angle)
    {
        await Server.WaitPost(() => _sTransform.SetLocalRotation(SPlayer, angle));
        await RunTicks(5);
    }

    private Entity<SpriteComponent> CSprite()
    {
        return (CPlayer, CEntMan.GetComponent<SpriteComponent>(CPlayer));
    }

    private int Index(HumanoidVisualLayers key)
    {
        Assert.That(_cSprite.LayerMapTryGet(CPlayer, key, out var index, false), $"Missing layer {key}");
        return index;
    }

    private int Index(string key)
    {
        Assert.That(_cSprite.LayerMapTryGet(CPlayer, key, out var index, false), $"Missing layer {key}");
        return index;
    }

    private void AssertMarkingsBetween(int tail, int anchor)
    {
        var proto = _cProto.Index(TailMarking);
        var ids = proto.Sprites.Select(s => s.GetLayerID(proto.ID)).ToList();
        Assert.That(ids, Is.Not.Empty);

        foreach (var id in ids)
        {
            var index = Index(id);
            Assert.That(index, Is.GreaterThan(tail), $"{id} must be above Tail");
            Assert.That(index, Is.LessThan(anchor), $"{id} must stay inside the tail block");
        }
    }
}

[TestOf(typeof(TailLayeringSystem))]
public sealed class TailOverlayLayeringTest : InteractionTest
{
    protected override string PlayerPrototype => "MobHarpy";
    private static readonly ProtoId<MarkingPrototype> WingMarking = "HarpyWingDefaultHuescale";

    [SidedDependency(Side.Server)] private SharedVisualBodySystem _sVisualBody = default!;
    [SidedDependency(Side.Server)] private SharedTransformSystem _sTransform = default!;
    [SidedDependency(Side.Client)] private SpriteSystem _cSprite = default!;
    [SidedDependency(Side.Client)] private IPrototypeManager _cProto = default!;

    [Test]
    public async Task TailOverlayMovesWithTail()
    {
        await Server.WaitPost(() =>
        {
            _sVisualBody.ApplyMarkings(SPlayer, new()
            {
                ["Torso"] = new()
                {
                    [HumanoidVisualLayers.TailOverlay] = [new(WingMarking, 1)],
                },
            });
            _sTransform.SetLocalRotation(SPlayer, Angle.Zero);
        });
        await RunTicks(5);

        await Client.WaitAssertion(() =>
        {
            Assert.That(_cSprite.LayerMapTryGet(CPlayer, HumanoidVisualLayers.Chest, out var chest, false));
            Assert.That(_cSprite.LayerMapTryGet(CPlayer, HumanoidVisualLayers.Tail, out var tail, false));
            Assert.That(_cSprite.LayerMapTryGet(CPlayer, HumanoidVisualLayers.TailOverlay, out var overlay, false));
            Assert.That(tail, Is.LessThan(overlay));
            Assert.That(overlay, Is.LessThan(chest));

            var proto = _cProto.Index(WingMarking);
            foreach (var id in proto.Sprites.Select(s => s.GetLayerID(proto.ID)))
            {
                Assert.That(_cSprite.LayerMapTryGet(CPlayer, id, out var index, false), $"Missing layer {id}");
                Assert.That(index, Is.GreaterThan(overlay));
                Assert.That(index, Is.LessThan(chest));
            }
        });
    }
}
