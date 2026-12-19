#nullable enable
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Shared.Power.EntitySystems;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Systems;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests.Weapons;

[TestOf(typeof(StationaryGunSystem))]
public sealed class StationaryGunTest : GameTest
{
    private const string Gun = "ShuttleGunKinetic";
    private const string PirateCannon = "ShuttleGunPirateCannon";

    [SidedDependency(Side.Server)] private SharedGunSystem _gun = default!;
    [SidedDependency(Side.Server)] private SharedPowerReceiverSystem _power = default!;
    [SidedDependency(Side.Server)] private SharedTransformSystem _transform = default!;

    [Test]
    public async Task UnpoweredGunCannotShoot()
    {
        var gun = await SpawnGun(Gun, powered: false);

        await Server.WaitAssertion(() =>
        {
            Assert.That(Xform(gun).Anchored, Is.True);
            Assert.That(_gun.AttemptShoot((gun, SComp<GunComponent>(gun))), Is.False);

            var nextPopup = SComp<StationaryGunComponent>(gun).NextPopup;
            Assert.That(nextPopup, Is.GreaterThan(TimeSpan.Zero));

            Assert.That(_gun.AttemptShoot((gun, SComp<GunComponent>(gun))), Is.False);
            Assert.That(SComp<StationaryGunComponent>(gun).NextPopup, Is.EqualTo(nextPopup));
        });
    }

    [Test]
    public async Task PoweredAnchoredGunShoots()
    {
        var gun = await SpawnGun(Gun, powered: true);

        await Server.WaitAssertion(() =>
            Assert.That(_gun.AttemptShoot((gun, SComp<GunComponent>(gun))), Is.True));
    }

    [Test]
    public async Task UnanchoredGunCannotShoot()
    {
        var gun = await SpawnGun(Gun, powered: true);

        await Server.WaitAssertion(() =>
        {
            _transform.Unanchor(gun, Xform(gun));
            Assert.That(Xform(gun).Anchored, Is.False);
            Assert.That(_gun.AttemptShoot((gun, SComp<GunComponent>(gun))), Is.False);
        });
    }

    [Test]
    public async Task PirateCannonDoesNotNeedPower()
    {
        var cannon = await SpawnGun(PirateCannon, powered: false);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SComp<StationaryGunComponent>(cannon).RequirePower, Is.False);
            Assert.That(SComp<StationaryGunComponent>(cannon).RequireAnchored, Is.True);
            Assert.That(_power.IsPowered(cannon), Is.True);
        });
    }

    private async Task<EntityUid> SpawnGun(string prototype, bool powered)
    {
        var map = await CreateTestMap();
        EntityUid gun = default;

        await Server.WaitPost(() =>
        {
            gun = SSpawnAtPosition(prototype, map.GridCoords);
            if (powered)
                _power.SetNeedsPower(gun, false);
        });

        await RunTicksSync(2);
        return gun;
    }

    private TransformComponent Xform(EntityUid uid)
    {
        return SComp<TransformComponent>(uid);
    }
}
