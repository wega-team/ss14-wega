using Content.Server.Objectives.Systems;
using Content.Shared.Roles;
using Robust.Shared.Prototypes;

namespace Content.Server.Objectives.Components;

/// <summary>
/// Objective condition: scan minds of crew members with specified jobs until the target is found.
/// </summary>
[RegisterComponent, Access(typeof(KidnapConditionSystem))]
public sealed partial class KidnapConditionComponent : Component
{
    /// <summary>
    /// Job prototypes that can be picked as targets.
    /// </summary>
    [DataField(required: true)]
    public List<ProtoId<JobPrototype>> AllowedJobs = new();

    /// <summary>
    /// How many distinct jobs to pick as candidates.
    /// </summary>
    [DataField]
    public int JobCount = 3;

    /// <summary>
    /// Minimum number of scans required to complete.
    /// </summary>
    [DataField]
    public int MinScans = 3;

    /// <summary>
    /// Maximum number of scans required to complete.
    /// </summary>
    [DataField]
    public int MaxScans = 6;

    /// <summary>
    /// Jobs picked from <see cref="AllowedJobs"/> on assignment.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public List<ProtoId<JobPrototype>> TargetJobs = new();

    /// <summary>
    /// The specific mind ID that must be scanned, picked on assignment.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public EntityUid? Target;

    /// <summary>
    /// Minds already scanned.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public HashSet<EntityUid> ScannedMinds = new();

    /// <summary>
    /// Actual number of scans required, rolled from <see cref="MinScans"/>–<see cref="MaxScans"/> on assignment.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public int RequiredScans;

    /// <summary>
    /// Whether the target mind has been scanned.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public bool TargetScanned;
}
