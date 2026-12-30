using Content.Shared.Actions;
using Content.Shared.Dataset;
using Robust.Shared.Prototypes;

namespace Content.Shared.Ninja.Components;

/// <summary>
/// Added to a borg chassis when the chameleon module is installed.
/// Provides a toggle action to switch between ninja skin and original chassis skin.
/// While disguised, the borg's name and description change to avoid metagaming.
/// </summary>
[RegisterComponent]
public sealed partial class NinjaBorgChameleonComponent : Component
{
    /// <summary>
    /// Prototype of the toggle action granted while this component is present.
    /// </summary>
    [DataField]
    public EntProtoId ToggleAction = "ActionNinjaBorgToggleChameleon";

    /// <summary>
    /// Runtime entity for the granted toggle action. Added in <c>ComponentInit</c>,
    /// removed in <c>ComponentShutdown</c>.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public EntityUid? ToggleActionEntity;

    /// <summary>
    /// Whether the borg is currently disguised as a standard borg.
    /// </summary>
    [DataField]
    public bool IsDisguised;

    /// <summary>
    /// Dataset to pick a random disguise name from (same dataset as real borgs).
    /// </summary>
    [DataField]
    public ProtoId<LocalizedDatasetPrototype> DisguisedNameDataset = "NamesBorg";

    /// <summary>
    /// Locale key for the description shown while disguised.
    /// </summary>
    [DataField]
    public string DisguisedDescription = "ninja-borg-chameleon-disguised-description";

    /// <summary>
    /// The random name picked for the current disguise session.
    /// Runtime-only — cleared on next disguise.
    /// </summary>
    public string? PickedDisguiseName;

    /// <summary>
    /// Original entity name, saved before the first disguise.
    /// Restored when the disguise is removed.
    /// </summary>
    public string? OriginalName;

    /// <summary>
    /// Original entity description, saved before the first disguise.
    /// Restored when the disguise is removed.
    /// </summary>
    public string? OriginalDescription;

    /// <summary>
    /// Original synth-ID identifier, saved before the first disguise.
    /// Restored when the disguise is removed.
    /// </summary>
    public string? OriginalIdentifier;
}

/// <summary>
/// Raised when the ninja borg's chameleon toggle action is used.
/// </summary>
public sealed partial class NinjaBorgToggleChameleonEvent : InstantActionEvent;
