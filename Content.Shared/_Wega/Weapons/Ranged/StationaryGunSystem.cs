using Content.Shared.Popups;
using Content.Shared.Power.EntitySystems;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Events;
using Robust.Shared.Timing;

namespace Content.Shared.Weapons.Ranged.Systems;

public sealed partial class StationaryGunSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedPowerReceiverSystem _power = default!;

    [SubscribeLocalEvent]
    private void OnShotAttempted(Entity<StationaryGunComponent> ent, ref ShotAttemptedEvent args)
    {
        if (ent.Comp.RequireAnchored && !Transform(ent).Anchored)
        {
            Block(ent, ref args, "stationary-gun-not-anchored");
            return;
        }

        if (ent.Comp.RequirePower && !_power.IsPowered(ent.Owner))
            Block(ent, ref args, "stationary-gun-no-power");
    }

    private void Block(Entity<StationaryGunComponent> ent, ref ShotAttemptedEvent args, LocId message)
    {
        args.Cancel();

        if (_timing.CurTime < ent.Comp.NextPopup)
            return;

        ent.Comp.NextPopup = _timing.CurTime + ent.Comp.PopupCooldown;
        _popup.PopupEntity(Loc.GetString(message), ent, PopupType.SmallCaution);
    }
}
