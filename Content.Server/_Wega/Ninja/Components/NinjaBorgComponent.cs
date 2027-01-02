namespace Content.Server.Ninja.Components;

/// <summary>
/// Placed on a BorgChassisNinja entity while a <see cref="NinjaBorgBrainChipComponent"/> brain is installed.
/// Stores reversion data so the original chassis can be re-spawned when the chip is removed.
/// </summary>
[RegisterComponent]
public sealed partial class NinjaBorgComponent : Component
{
    [ViewVariables(VVAccess.ReadOnly)]
    public EntityUid NinjaOwner;

    /// <summary>
    /// Entity prototype ID of the original borg chassis (e.g. "BorgChassisMedical").
    /// </summary>
    [ViewVariables]
    public string OriginalPrototype = string.Empty;

    /// <summary>
    /// Original entity name so it can be restored on revert.
    /// </summary>
    [ViewVariables]
    public string OriginalName = string.Empty;
}
