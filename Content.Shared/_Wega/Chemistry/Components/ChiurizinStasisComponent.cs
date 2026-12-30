namespace Content.Shared.Chemistry.Components;

/// <summary>
/// Applied to an entity that is currently in Chiurizin stasis.
/// When <see cref="Timer"/> reaches zero, godmode is disabled and the entity
/// is teleported back to their saved position (if any).
/// </summary>
[RegisterComponent]
public sealed partial class ChiurizinStasisComponent : Component
{
    /// <summary>
    /// Remaining stasis duration in seconds.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public float Timer;

    /// <summary>
    /// Accumulated time towards the next passive heal tick.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public float HealAccumulator;

    /// <summary>
    /// Visual effect entity spawned at the stasis target.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public EntityUid? VisualEntity;

    /// <summary>
    /// Whether we added <c>StealthComponent</c> ourselves — if true, it is removed
    /// when stasis ends; if false, only visibility is restored.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public bool AddedStealth;

    /// <summary>
    /// Visibility to restore on stasis end when the entity already had <c>StealthComponent</c>.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public float OriginalVisibility = 1f;
}
