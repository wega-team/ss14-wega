using Robust.Shared.Map;

namespace Content.Shared.Chemistry.Components;

/// <summary>
/// Per-entity Chiurizin state: elapsed metabolism cycles, years rejuvenated,
/// and the last saved teleport position.
/// </summary>
[RegisterComponent]
public sealed partial class ChiurizinStateComponent : Component
{
    /// <summary>
    /// Number of metabolism cycles elapsed since the effect last started.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public int CycleCount;

    /// <summary>
    /// Total number of years the entity has been rejuvenated (age reduction, capped).
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public int TotalRejuvenations;

    /// <summary>
    /// Last saved map coordinates, used by the overdose teleport effect.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public MapCoordinates? SavedPosition;
}
