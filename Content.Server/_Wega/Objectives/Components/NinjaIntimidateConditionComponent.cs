using Content.Server.Objectives.Systems;

namespace Content.Server.Objectives.Components;

/// <summary>
/// Objective condition: deal accumulated damage to the target without killing them.
/// Depends on <see cref="TargetObjectiveComponent"/> for the target.
/// A <see cref="NinjaIntimidateTrackerComponent"/> is added to the target's entity on assignment.
/// </summary>
[RegisterComponent, Access(typeof(NinjaIntimidateConditionSystem))]
public sealed partial class NinjaIntimidateConditionComponent : Component
{
    /// <summary>
    /// Minimum damage threshold, rolled on assignment.
    /// </summary>
    [DataField]
    public float MinDamage = 80f;

    /// <summary>
    /// Maximum damage threshold, rolled on assignment.
    /// </summary>
    [DataField]
    public float MaxDamage = 200f;

    /// <summary>
    /// Actual damage threshold, rolled from <see cref="MinDamage"/>–<see cref="MaxDamage"/> on assignment.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public float DamageThreshold = 100f;

    /// <summary>
    /// Running total of positive damage deltas received by the target.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public float AccumulatedDamage;

    /// <summary>
    /// Owned entity of the target, cached for cleanup on shutdown.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public EntityUid? TrackedEntity;
}
