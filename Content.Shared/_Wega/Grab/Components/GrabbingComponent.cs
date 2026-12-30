namespace Content.Shared.Grab.Components;

/// <summary>
/// Added to the entity that is performing a grab.
/// </summary>
[RegisterComponent]
public sealed partial class GrabbingComponent : Component
{
    /// <summary>
    /// The entity currently being grabbed.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public EntityUid Victim;

    /// <summary>
    /// Earliest time the grabber can escalate to the next phase.
    /// </summary>
    public TimeSpan NextPhaseChangeTime;

    /// <summary>
    /// Set when the pull should be restarted on the next Update tick
    /// (e.g. after an external pull stop while the grab is still active).
    /// </summary>
    public bool NeedsPullRestart;

    /// <summary>
    /// Set when the grabber intentionally releases at max phase — the upcoming
    /// pull stop should release the grab instead of restarting the pull.
    /// </summary>
    public bool PendingUserRelease;

    /// <summary>
    /// Set at the very start of a release to prevent re-entrant release calls
    /// from event chains (e.g. virtual item deletion cascades).
    /// </summary>
    public bool IsReleasing;
}
