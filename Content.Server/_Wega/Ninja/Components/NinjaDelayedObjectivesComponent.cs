using Content.Server.Antag.Components;
using Robust.Shared.Prototypes;

namespace Content.Server.Ninja.Components;

/// <summary>
/// Assigns objectives to ninja after crew has spawned,
/// so that PickRandomPerson can find valid targets.
/// </summary>
[RegisterComponent]
public sealed partial class NinjaDelayedObjectivesComponent : Component
{
    /// <summary>
    /// Objective sets to roll randomly, each with its own probability and pick limit.
    /// Assignment stops when <see cref="MaxDifficulty"/> is reached (or every set has
    /// been attempted).
    /// </summary>
    [DataField, ViewVariables(VVAccess.ReadOnly)]
    public List<AntagObjectiveSet> Sets = new();

    /// <summary>
    /// Objectives assigned unconditionally to every ninja, before any random sets are rolled.
    /// </summary>
    [DataField, ViewVariables(VVAccess.ReadOnly)]
    public List<EntProtoId> FixedObjectives = new();

    /// <summary>
    /// Upper bound on the total difficulty of randomly-rolled objectives.
    /// Fixed objectives from <see cref="FixedObjectives"/> are not counted against it.
    /// </summary>
    [DataField]
    public float MaxDifficulty = 5f;
}
