using Content.Shared.Actions;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.Overlays;

/// <summary>
/// Multi-mode HUD switcher. Inherits <see cref="ToggleableHudComponent"/> so the entity
/// exposes exactly one on/off toggle action (from this component) — mode components are
/// pure data added/removed by the switcher and should have <c>autoAddToggleAction: false</c>
/// in YAML to avoid duplicate toggle buttons.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class ModeHudSwitcherComponent : ToggleableHudComponent
{
    /// <summary>
    /// Available modes, in cycle order.
    /// </summary>
    [DataField(required: true)]
    public List<ModeHudData> Modes = new();

    /// <summary>
    /// Index in <see cref="Modes"/> of the active mode. -1 = no mode selected yet.
    /// </summary>
    [DataField, AutoNetworkedField]
    public int CurrentIndex = -1;

    /// <summary>
    /// Action prototype for cycling modes.
    /// </summary>
    [DataField]
    public EntProtoId CycleAction = "ActionCycleMode";

    /// <summary>
    /// Action entity created on map-init.
    /// </summary>
    [DataField, AutoNetworkedField]
    public EntityUid? CycleActionEntity;

    /// <summary>
    /// Whether to show the mode's name as a popup when cycling.
    /// </summary>
    [DataField]
    public bool PopupOnSwitch = true;

    /// <summary>
    /// Component types added by the current mode. Runtime only; used to remove them
    /// cleanly when switching or disabling.
    /// </summary>
    [ViewVariables]
    public List<Type> AddedComponentTypes = new();
}

/// <summary>
/// One mode of <see cref="ModeHudSwitcherComponent"/>. Inline in the component's YAML —
/// no separate prototype required.
/// </summary>
[DataDefinition]
public sealed partial class ModeHudData
{
    /// <summary>
    /// Localized name shown in popups when cycling.
    /// </summary>
    [DataField(required: true)]
    public LocId Name = default!;

    /// <summary>
    /// Components added to the entity while this mode is active.
    /// Removed automatically when switching away or when HUD is disabled.
    /// </summary>
    [DataField(required: true)]
    public ComponentRegistry Components = new();
}

public sealed partial class CycleHudModeEvent : InstantActionEvent;

/// <summary>
/// Raised directed on the mode-switcher entity when the active mode changes.
/// <see cref="PreviousIndex"/> equals <see cref="NewIndex"/> on re-apply
/// (e.g. after re-equipping an item). <see cref="Mode"/> is null when the switcher
/// is disabled (index = -1).
/// </summary>
[ByRefEvent]
public record struct ModeSwitchedEvent(int PreviousIndex, int NewIndex, ModeHudData? Mode);

/// <summary>
/// Raised directed on the HUD entity when <see cref="ToggleableHudComponent.Enabled"/> changes.
/// </summary>
[ByRefEvent]
public record struct HudEnabledChangedEvent(bool Enabled);
