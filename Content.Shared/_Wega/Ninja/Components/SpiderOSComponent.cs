using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.Ninja.Components;

/// <summary>
/// Placed on the ninja suit. Holds the player's SpiderOS customisation choices
/// (suit gender, style, colour, ability picks), activation state, and server-side
/// shuttle/link state.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class SpiderOSComponent : Component
{
    /// <summary>
    /// Prototype for the ninja suit equipped on activation.
    /// </summary>
    [DataField]
    public EntProtoId SuitProto = "ClothingOuterSuitSpaceNinja";

    /// <summary>
    /// Prototype for the ninja mask equipped on activation.
    /// </summary>
    [DataField]
    public EntProtoId MaskProto = "ClothingMaskNinja";

    /// <summary>
    /// Prototype for the ninja helmet equipped on activation.
    /// </summary>
    [DataField]
    public EntProtoId HelmetProto = "ClothingHeadHelmetSpaceNinja";

    /// <summary>
    /// Prototype for the ninja gloves equipped on activation.
    /// </summary>
    [DataField]
    public EntProtoId GlovesProto = "ClothingHandsGlovesSpaceNinja";

    /// <summary>
    /// Prototype for the ninja shoes equipped on activation.
    /// </summary>
    [DataField]
    public EntProtoId ShoesProto = "ClothingShoesSpaceNinja";

    /// <summary>
    /// Suit gender choice.
    /// </summary>
    [DataField, AutoNetworkedField]
    public NinjaSuitGender SuitGender;

    /// <summary>
    /// Suit style variant choice.
    /// </summary>
    [DataField, AutoNetworkedField]
    public NinjaSuitStyle SuitStyleVariant;

    /// <summary>
    /// Suit colour choice. Defaults to green.
    /// </summary>
    [DataField, AutoNetworkedField]
    public NinjaSuitColor SuitColor = NinjaSuitColor.Green;

    /// <summary>
    /// Whether the suit has been activated. Locks customisation (ability picks, styles)
    /// and enables all suit powers.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool IsActivated;

    /// <summary>
    /// One entry per ability row (5 rows). Value = ability column chosen.
    /// </summary>
    [DataField, AutoNetworkedField]
    public NinjaAbilityChoice[] AbilityChoices =
    {
        NinjaAbilityChoice.Ghost,
        NinjaAbilityChoice.Ghost,
        NinjaAbilityChoice.Ghost,
        NinjaAbilityChoice.Ghost,
        NinjaAbilityChoice.Ghost,
    };

    /// <summary>
    /// Returns the <c>ClothingComponent.EquippedState</c> suffix for the ninja suit
    /// matching the given customisation choices.
    /// </summary>
    public static string GetSuitEquippedState(NinjaSuitGender gender, NinjaSuitStyle styleVariant, NinjaSuitColor color)
    {
        var style = styleVariant == NinjaSuitStyle.Classic ? "classic" : "new";
        var col = color switch
        {
            NinjaSuitColor.Red => "red",
            NinjaSuitColor.Blue => "blue",
            _ => "green",
        };
        var f = gender == NinjaSuitGender.Female ? "_f" : "";
        return $"equipped_ninja_suit_{style}_{col}{f}";
    }

    /// <summary>
    /// Returns the <c>ClothingComponent.EquippedState</c> suffix for the ninja mask
    /// matching the given customisation choices.
    /// </summary>
    public static string GetMaskEquippedState(NinjaSuitStyle styleVariant, NinjaSuitColor color)
    {
        var style = styleVariant == NinjaSuitStyle.Classic ? "classic" : "new";
        var col = color switch
        {
            NinjaSuitColor.Red => "red",
            NinjaSuitColor.Blue => "blue",
            _ => "green",
        };
        return $"equipped-ninja_mask_{style}_{col}";
    }

    /// <summary>
    /// Returns the <c>ClothingComponent.EquippedState</c> suffix for the ninja gloves
    /// matching the given customisation choices.
    /// </summary>
    public static string GetGlovesEquippedState(NinjaSuitStyle styleVariant, NinjaSuitColor color)
    {
        var style = styleVariant == NinjaSuitStyle.Classic ? "classic" : "new";
        var col = color switch
        {
            NinjaSuitColor.Red => "red",
            NinjaSuitColor.Blue => "blue",
            _ => "green",
        };
        return $"equipped_ninja_gloves_{style}_{col}";
    }

    /// <summary>
    /// Returns the <c>ClothingComponent.EquippedState</c> suffix for the ninja helmet
    /// matching the given style variant.
    /// </summary>
    public static string GetHelmetEquippedState(NinjaSuitStyle styleVariant)
    {
        return styleVariant == NinjaSuitStyle.New ? "equipped-ninja_hood_new" : "equipped-ninja_hood_classic";
    }

    /// <summary>
    /// Returns the <c>ClothingComponent.EquippedState</c> suffix for the energy katana
    /// on the belt, matching the given colour.
    /// </summary>
    public static string GetKatanaEquippedBeltState(NinjaSuitColor color)
    {
        return color switch
        {
            NinjaSuitColor.Red => "equipped-BELT-red",
            NinjaSuitColor.Blue => "equipped-BELT-blue",
            _ => "equipped-BELT-green",
        };
    }

    /// <summary>
    /// Returns the <c>ClothingComponent.EquippedState</c> suffix for the energy katana
    /// on the back, matching the given colour.
    /// </summary>
    public static string GetKatanaEquippedBackState(NinjaSuitColor color)
    {
        return color switch
        {
            NinjaSuitColor.Red => "equipped-BACKPACK-red",
            NinjaSuitColor.Blue => "equipped-BACKPACK-blue",
            _ => "equipped-BACKPACK-green",
        };
    }

    /// <summary>
    /// Combined style+colour index for the headset's icon <c>GenericVisualizer</c> (0-5).
    /// </summary>
    public static int GetHeadsetVariant(NinjaSuitStyle styleVariant, NinjaSuitColor color)
        => (int)styleVariant * 3 + (int)color;

    /// <summary>
    /// Combined style+colour index for the mask's icon <c>GenericVisualizer</c> (0-5).
    /// </summary>
    public static int GetMaskVariant(NinjaSuitStyle styleVariant, NinjaSuitColor color)
        => (int)styleVariant * 3 + (int)color;

    /// <summary>
    /// Combined style+colour index for the gloves' icon <c>GenericVisualizer</c> (0-5).
    /// </summary>
    public static int GetGlovesVariant(NinjaSuitStyle styleVariant, NinjaSuitColor color)
        => (int)styleVariant * 3 + (int)color;

    /// <summary>
    /// Combined style+gender+colour index for the suit's icon <c>GenericVisualizer</c> (0-11).
    /// </summary>
    public static int GetSuitVariant(NinjaSuitGender gender, NinjaSuitStyle styleVariant, NinjaSuitColor color)
        => (int)styleVariant * 6 + (int)gender * 3 + (int)color;

    /// <summary>
    /// Helmet icon index (0 = classic, 1 = new).
    /// </summary>
    public static int GetHelmetVariant(NinjaSuitStyle styleVariant) => (int)styleVariant;

    /// <summary>
    /// The shuttle bound to this suit, if any. Set once on first SpiderOS open on the
    /// ninja planet's map; preserved after the shuttle takes off.
    /// </summary>
    public EntityUid? LinkedShuttle;

    /// <summary>
    /// The ninja facility bound to this suit, if any. Set once on first SpiderOS open.
    /// </summary>
    public EntityUid? LinkedFacility;

    /// <summary>
    /// True while the activation terminal sequence is playing.
    /// Blocks UI close (reopens) and further activation attempts.
    /// </summary>
    public bool IsInitializing;

    /// <summary>
    /// Locale-resolved text of the line currently shown on the activation terminal.
    /// Null while the terminal is idle.
    /// </summary>
    public string? CurrentTerminalLine;

    /// <summary>
    /// True once the activation terminal sequence has finished.
    /// </summary>
    public bool TerminalFinished;
}
