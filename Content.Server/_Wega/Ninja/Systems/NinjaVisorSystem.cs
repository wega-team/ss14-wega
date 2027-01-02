using Content.Server.Overlays;
using Content.Shared._Wega.NinjaVisor;
using Content.Shared.Inventory.Events;
using Content.Shared.Overlays;
using Content.Shared.Shaders;

namespace Content.Server._Wega.NinjaVisor;

public sealed partial class NinjaVisorSystem : EntitySystem
{
    [Dependency] private ModeHudSwitcherSystem _switcher = default!;

    [SubscribeLocalEvent]
    private void OnEquipped(Entity<NinjaVisorComponent> ent, ref GotEquippedEvent args)
    {
        if (!TryComp<ModeHudSwitcherComponent>(ent.Owner, out var switcher))
            return;

        _switcher.ReapplyMode((ent.Owner, switcher));
    }

    [SubscribeLocalEvent]
    private void OnUnequipped(Entity<NinjaVisorComponent> ent, ref GotUnequippedEvent args)
    {
        if (!TryComp<ModeHudSwitcherComponent>(ent.Owner, out var switcher))
            return;

        _switcher.ClearModeComponents((ent.Owner, switcher));
    }

    [SubscribeLocalEvent]
    private void OnModeSwitched(Entity<NinjaVisorComponent> ent, ref ModeSwitchedEvent args)
    {
        if (args.NewIndex < 0)
            return;

        if (TryComp<ClothingNightVisionComponent>(ent.Owner, out var nv))
        {
            nv.Tint = ent.Comp.NightVisionColor;
            Dirty(ent.Owner, nv);
        }
    }
}
