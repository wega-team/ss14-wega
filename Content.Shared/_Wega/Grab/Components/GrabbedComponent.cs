namespace Content.Shared.Grab.Components;

/// <summary>
/// Added to the victim of a grab. Blocks movement until the victim escapes.
/// </summary>
[RegisterComponent]
public sealed partial class GrabbedComponent : Component
{
    /// <summary>
    /// Who is grabbing this entity.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public EntityUid Grabber;

    /// <summary>
    /// Current grab phase (1–3). Higher phases are harder to escape.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public int Phase = 1;

    /// <summary>
    /// Set while the grabber is initiating the pull that backs this grab.
    /// Used to skip interception of the grabber's own pull attempt.
    /// </summary>
    public bool IsInitiating = true;

    /// <summary>
    /// Earliest time the victim can attempt another escape.
    /// </summary>
    public TimeSpan NextEscapeAttemptTime;
}
