using Content.IntegrationTests.Fixtures;
using Content.Shared.CombatMode.Pacification;
using Content.Shared.DragDrop;
using Content.Shared.HangedMan;
using Content.Shared.Inventory;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests;

public sealed class HangedManTest : GameTest
{
    [Test]
    public async Task DragAndRelease()
    {
        await CreateTestMap();
        EntityUid target = default;
        await Server.WaitAssertion(() =>
        {
            var actor = SSpawnAtPosition("MobHuman", TestMap.GridCoords);
            target = SSpawnAtPosition("MobHuman", TestMap.GridCoords);
            var structure = SSpawnAtPosition("HangedManStructure", TestMap.GridCoords);
            SEntMan.AddComponent<PacifiedComponent>(actor);
            var attempt = new CanDropTargetEvent(actor, target);
            SEntMan.EventBus.RaiseLocalEvent(structure, ref attempt);
            Assert.That(attempt.CanDrop, Is.False);
            SEntMan.RemoveComponent<PacifiedComponent>(actor);
            SComp<HangedManStructureComponent>(structure).HangDelay = SGameTiming.TickPeriod;
            var drag = new DragDropTargetEvent(actor, target);
            SEntMan.EventBus.RaiseLocalEvent(structure, ref drag);
            Assert.That(drag.Handled, Is.True);
        });
        await RunTicksSync(4);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.HasComponent<HangedManVictimComponent>(target), Is.True);
            Assert.That(SComp<TransformComponent>(target).Anchored, Is.True);
            Server.System<SharedTransformSystem>().Unanchor(target);
            Assert.That(SEntMan.HasComponent<HangedManVictimComponent>(target), Is.False);
            Assert.That(Server.System<InventorySystem>().TryGetSlotEntity(target, "neck", out _), Is.False);
        });
    }
}
