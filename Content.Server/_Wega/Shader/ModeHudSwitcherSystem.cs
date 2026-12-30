using Content.Shared.Actions;
using Content.Shared.Overlays;
using Content.Shared.Popups;
using JetBrains.Annotations;

namespace Content.Server.Overlays;

public sealed partial class ModeHudSwitcherSystem : SharedToggleableEquipmentHudSystem<ModeHudSwitcherComponent>
{
    [Dependency] private ActionContainerSystem _actionContainer = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    protected override void OnMapInit(Entity<ModeHudSwitcherComponent> ent, ref MapInitEvent args)
    {
        base.OnMapInit(ent, ref args);

        _actionContainer.EnsureAction(ent.Owner, ref ent.Comp.CycleActionEntity, ent.Comp.CycleAction);
        Dirty(ent.Owner, ent.Comp);
    }

    protected override void OnShutdown(Entity<ModeHudSwitcherComponent> ent, ref ComponentShutdown args)
    {
        base.OnShutdown(ent, ref args);

        _actions.RemoveAction(ent.Owner, ent.Comp.CycleActionEntity);
        RemoveModeComponents(ent);
    }

    protected override void OnGetItemActions(Entity<ModeHudSwitcherComponent> ent, ref GetItemActionsEvent args)
    {
        base.OnGetItemActions(ent, ref args);

        if (args.InHands)
            return;

        args.AddAction(ent.Comp.CycleActionEntity);
    }

    [SubscribeLocalEvent]
    private void OnCycleMode(Entity<ModeHudSwitcherComponent> ent, ref CycleHudModeEvent args)
    {
        if (args.Handled || ent.Comp.Modes.Count == 0)
            return;

        args.Handled = true;

        if (!ent.Comp.Enabled)
        {
            _popup.PopupEntity(Loc.GetString("hud-mode-disabled"), args.Performer, args.Performer);
            return;
        }

        var next = (ent.Comp.CurrentIndex + 1) % ent.Comp.Modes.Count;
        SetMode(ent, next, args.Performer);
    }

    [SubscribeLocalEvent]
    private void OnHudEnabledChanged(Entity<ModeHudSwitcherComponent> ent, ref HudEnabledChangedEvent args)
    {
        if (!args.Enabled)
        {
            RemoveModeComponents(ent);
            return;
        }

        if (ent.Comp.CurrentIndex < 0)
        {
            ent.Comp.CurrentIndex = 0;
            Dirty(ent.Owner, ent.Comp);
        }

        if (ent.Comp.CurrentIndex < ent.Comp.Modes.Count)
        {
            ApplyMode(ent, ent.Comp.CurrentIndex);
            RaiseSwitched(ent, ent.Comp.CurrentIndex, ent.Comp.CurrentIndex);
        }
    }

    /// <summary>
    /// Re-raises <see cref="ModeSwitchedEvent"/> for the current mode without changing the index.
    /// No-op if the HUD is disabled. Used on re-equip.
    /// </summary>
    [PublicAPI]
    public void ReapplyMode(Entity<ModeHudSwitcherComponent> ent)
    {
        if (!ent.Comp.Enabled)
            return;

        if (ent.Comp.CurrentIndex < 0 || ent.Comp.CurrentIndex >= ent.Comp.Modes.Count)
            return;

        RemoveModeComponents(ent);
        ApplyMode(ent, ent.Comp.CurrentIndex);
        RaiseSwitched(ent, ent.Comp.CurrentIndex, ent.Comp.CurrentIndex);
    }

    /// <summary>
    /// Removes the mode components without touching the index or Enabled state.
    /// Used on unequip to clear stale state while keeping the mode selection.
    /// </summary>
    [PublicAPI]
    public void ClearModeComponents(Entity<ModeHudSwitcherComponent> ent)
    {
        RemoveModeComponents(ent);
    }

    /// <summary>
    /// Disables the current mode: removes mode components and resets index to -1.
    /// </summary>
    [PublicAPI]
    public void Disable(Entity<ModeHudSwitcherComponent> ent)
    {
        var prev = ent.Comp.CurrentIndex;
        if (prev < 0)
            return;

        RemoveModeComponents(ent);

        ent.Comp.CurrentIndex = -1;
        Dirty(ent.Owner, ent.Comp);

        var ev = new ModeSwitchedEvent(prev, -1, null);
        RaiseLocalEvent(ent.Owner, ref ev);
    }

    private void SetMode(Entity<ModeHudSwitcherComponent> ent, int index, EntityUid? performer = null)
    {
        if (index < 0 || index >= ent.Comp.Modes.Count)
            return;

        var prev = ent.Comp.CurrentIndex;
        if (prev == index)
            return;

        RemoveModeComponents(ent);

        ent.Comp.CurrentIndex = index;
        Dirty(ent.Owner, ent.Comp);

        ApplyMode(ent, index);
        RaiseSwitched(ent, prev, index);

        if (performer != null && ent.Comp.PopupOnSwitch)
        {
            var mode = ent.Comp.Modes[index];
            if (!string.IsNullOrEmpty(mode.Name))
                _popup.PopupEntity(Loc.GetString(mode.Name), performer.Value, performer.Value);
        }
    }

    private void RaiseSwitched(Entity<ModeHudSwitcherComponent> ent, int prev, int current)
    {
        var mode = ent.Comp.Modes[current];
        var ev = new ModeSwitchedEvent(prev, current, mode);
        RaiseLocalEvent(ent.Owner, ref ev);
    }

    private void ApplyMode(Entity<ModeHudSwitcherComponent> ent, int index)
    {
        var mode = ent.Comp.Modes[index];
        if (mode.Components.Count == 0)
            return;

        EntityManager.AddComponents(ent.Owner, mode.Components);

        ent.Comp.AddedComponentTypes.Clear();
        foreach (var (_, component) in mode.Components)
            ent.Comp.AddedComponentTypes.Add(component.Component.GetType());
    }

    private void RemoveModeComponents(Entity<ModeHudSwitcherComponent> ent)
    {
        if (ent.Comp.AddedComponentTypes.Count == 0)
            return;

        foreach (var type in ent.Comp.AddedComponentTypes)
        {
            if (HasComp(ent.Owner, type))
                RemComp(ent.Owner, type);
        }

        ent.Comp.AddedComponentTypes.Clear();
    }
}
