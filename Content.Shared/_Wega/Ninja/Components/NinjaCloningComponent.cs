using Robust.Shared.GameStates;

namespace Content.Shared.Ninja.Components;

/// <summary>
/// Tracks the ninja's "Second Chance / Cloning" ability state.
/// Set on the ninja once the ability is chosen; on death the player's mind is transferred
/// to a fresh clone, which is then locked inside the bound capsule for
/// <see cref="CapsuleDuration"/> before ejection.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class NinjaCloningComponent : Component
{
    /// <summary>
    /// True while the clone is locked inside the capsule and waiting for ejection.
    /// Drives the client-side overlay.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool InCapsule;

    /// <summary>
    /// Whether this ninja (or clone) has already consumed the ability.
    /// Once true, no further cloning can happen — the player only gets one second chance.
    /// </summary>
    [DataField]
    public bool Used;

    /// <summary>
    /// Saved SpiderOS ability choices, copied onto the clone's suit on spawn.
    /// </summary>
    [DataField]
    public NinjaAbilityChoice[] SavedChoices = Array.Empty<NinjaAbilityChoice>();

    /// <summary>
    /// Saved SpiderOS suit colour, copied onto the clone's suit on spawn.
    /// </summary>
    [DataField]
    public NinjaSuitColor SavedSuitColor = NinjaSuitColor.Green;

    /// <summary>
    /// Saved SpiderOS suit gender, copied onto the clone's suit on spawn.
    /// </summary>
    [DataField]
    public NinjaSuitGender SavedSuitGender;

    /// <summary>
    /// Saved SpiderOS suit style variant, copied onto the clone's suit on spawn.
    /// </summary>
    [DataField]
    public NinjaSuitStyle SavedSuitStyleVariant;

    /// <summary>
    /// When the clone should be ejected from the capsule.
    /// </summary>
    [DataField]
    public TimeSpan RespawnAt;

    /// <summary>
    /// The capsule on the ninja planet this ninja is bound to.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public EntityUid? CapsuleEntity;

    /// <summary>
    /// How long the clone stays locked inside the capsule before being ejected.
    /// </summary>
    public static readonly TimeSpan CapsuleDuration = TimeSpan.FromSeconds(30);
}
