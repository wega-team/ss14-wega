namespace Content.Server.Ninja.Components;

/// <summary>
/// Short-lived energy clone spawned by the ninja's energy clones ability.
/// </summary>
[RegisterComponent]
public sealed partial class NinjaEnergyCloneComponent : Component
{
    /// <summary>
    /// The ninja that spawned this clone.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public EntityUid Ninja;

    /// <summary>
    /// Seconds since the last hostile-target scan.
    /// </summary>
    [ViewVariables]
    public float TargetScanTimer;

    /// <summary>
    /// Last observed melee swing timestamp, used to detect completed attacks.
    /// </summary>
    [ViewVariables]
    public TimeSpan LastNextAttack;
}
