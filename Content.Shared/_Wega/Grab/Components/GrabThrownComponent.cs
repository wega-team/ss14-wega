namespace Content.Shared.Grab.Components;

/// <summary>
/// Marker added to an entity that was just thrown by a grab release.
/// </summary>
[RegisterComponent]
public sealed partial class GrabThrownComponent : Component
{
    /// <summary>
    /// When this marker expires and can be removed.
    /// </summary>
    public TimeSpan ExpiresAt;
}
