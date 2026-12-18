using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Shared.Actions;
using Content.Shared.FixedPoint;
using Content.Shared.Overlays;
using Content.Shared.Store;
using Content.Shared.Store.Components;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests;

public sealed class SpaiThermalVisionTest : GameTest
{
    [Test]
    public async Task PurchaseAndToggle()
    {
        await CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var pai = SSpawnAtPosition("SyndicatePersonalAI", TestMap.GridCoords);
            var store = SComp<StoreComponent>(pai);
            var actions = Server.System<SharedActionsSystem>();
            Assert.That(SEntMan.HasComponent<ThermalVisionComponent>(pai), Is.False);
            var buy = new StoreBuyListingMessage("SPAIThermalVision", null) { Actor = pai };
            SEntMan.EventBus.RaiseLocalEvent(pai, buy);
            Assert.That(store.Balance["SiliconMemory"], Is.EqualTo((FixedPoint2) 115));
            var vision = SComp<ThermalVisionComponent>(pai);
            var toggle = actions.GetActions(pai).Single(a => a.Owner == vision.ActionEntity);
            Assert.That(vision.Enabled, Is.False);
            actions.PerformAction(pai, toggle);
            Assert.That(vision.Enabled, Is.True);
            actions.PerformAction(pai, toggle);
            Assert.That(vision.Enabled, Is.False);
        });
    }
}
