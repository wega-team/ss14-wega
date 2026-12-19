using Content.IntegrationTests.Fixtures;
using Content.Shared.Inventory;
using Content.Shared.Ninja.Components;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests;

public sealed class NinjaEquipmentTest : GameTest
{
    [Test]
    public async Task KatanaBindsOnEquip()
    {
        await CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var user = SSpawnAtPosition("MobHuman", TestMap.GridCoords);
            var ninja = SEntMan.AddComponent<SpaceNinjaComponent>(user);
            var katana = SSpawnAtPosition("EnergyKatana", TestMap.GridCoords);
            var inventory = Server.System<InventorySystem>();
            Assert.That(inventory.TryEquip(user, katana, "belt"), Is.True);
            Assert.That(ninja.Katana, Is.EqualTo(katana));
            var suit = SSpawnAtPosition("ClothingOuterSuitSpaceNinja", TestMap.GridCoords);
            Assert.That(inventory.TryEquip(user, suit, "outerClothing"), Is.True);
            Assert.That(ninja.Suit, Is.EqualTo(suit));
            Assert.That(SComp<NinjaSuitComponent>(suit).DashActionEntity, Is.Not.Null);
        });
    }
}
