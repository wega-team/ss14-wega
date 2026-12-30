using Robust.Shared.GameStates;
using Robust.Shared.Utility;

namespace Content.Shared.Actions.Components;

/// <summary>
/// Overrides an action's slot background in the action bar with a specific sprite.
/// If absent, the action bar falls back to the default slot background.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class ActionBackgroundComponent : Component
{
    /// <summary>
    /// Background sprite shown when the action is not ready (cooldown / disabled).
    /// </summary>
    [DataField, AutoNetworkedField]
    public SpriteSpecifier? Background;

    /// <summary>
    /// Background sprite shown when the action is ready. If null, <see cref="Background"/> is used.
    /// Can be an animated RSI state.
    /// </summary>
    [DataField, AutoNetworkedField]
    public SpriteSpecifier? BackgroundActive;
}
