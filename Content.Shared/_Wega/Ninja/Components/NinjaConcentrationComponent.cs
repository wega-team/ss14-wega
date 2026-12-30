using Content.Shared.Alert;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.Ninja.Components;

/// <summary>
/// Added to the ninja mob when the Widow Art suit is worn.
/// Tracks concentration state and current combo input history.
/// </summary>
[RegisterComponent]
public sealed partial class NinjaConcentrationComponent : Component
{
    /// <summary>
    /// Alert prototype shown while concentration is active (ready or on cooldown).
    /// </summary>
    [DataField]
    public ProtoId<AlertPrototype> ConcentrationAlert = "NinjaConcentration";

    /// <summary>
    /// Sequence of recent inputs against <see cref="ComboTarget"/>. Networked so the client
    /// can render the HUD combo pips.
    /// </summary>
    [DataField]
    public List<WidowInput> ComboHistory = new();

    /// <summary>
    /// Entity that recent inputs were made against. Switching targets clears the combo.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public EntityUid? ComboTarget;

    /// <summary>
    /// CurTime when the last input was recorded. Used to reset the combo after
    /// <see cref="ComboResetTime"/> seconds.
    /// </summary>
    [DataField]
    public TimeSpan LastInputTime;

    /// <summary>
    /// Server-only flag: true while the HUD icon is showing the cooldown animation.
    /// Used to fire <c>ShowAlert(severity=1)</c> exactly once when the cooldown expires.
    /// </summary>
    public bool AlertShowingCooldown;

    /// <summary>
    /// CurTime when the concentration cooldown expires (zero = no cooldown = concentrated).
    /// </summary>
    [DataField]
    public TimeSpan CooldownEnd;

    /// <summary>
    /// Cooldown after a normal successful combo.
    /// </summary>
    [DataField]
    public TimeSpan ConcentrationCooldown = TimeSpan.FromSeconds(15);

    /// <summary>
    /// Long cooldown after Neck Slice.
    /// </summary>
    [DataField]
    public TimeSpan NeckSliceCooldown = TimeSpan.FromSeconds(60);

    /// <summary>
    /// Combo sequence resets this many seconds after the last input.
    /// </summary>
    [DataField]
    public TimeSpan ComboResetTime = TimeSpan.FromSeconds(8);

    /// <summary>
    /// CurTime when the tornado spin ends (zero = not spinning).
    /// </summary>
    public TimeSpan TornadoSpinUntil;
}

[Serializable, NetSerializable]
public enum WidowInput : byte
{
    Harm,
    Disarm,
    Help,
    Grab,
}
