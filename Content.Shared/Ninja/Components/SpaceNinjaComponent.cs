using Content.Shared.Alert;
using Content.Shared.Ninja.Systems;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.Ninja.Components;

/// <summary>
/// Component placed on a mob to make it a space ninja, able to use suit and glove powers.
/// Contains ids of all ninja equipment.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(SharedSpaceNinjaSystem))]
public sealed partial class SpaceNinjaComponent : Component
{
    /// <summary>
    /// Currently worn suit
    /// </summary>
    [DataField, AutoNetworkedField]
    public EntityUid? Suit;

    /// <summary>
    /// Currently worn gloves, if enabled.
    /// </summary>
    [DataField, AutoNetworkedField]
    public EntityUid? Gloves;

    /// <summary>
    /// Bound katana, set once equipped and never removed.
    /// </summary>
    [DataField, AutoNetworkedField]
    public EntityUid? Katana;

    /// <summary>
    /// Objective to complete after calling in a threat.
    /// </summary>
    [DataField]
    public EntProtoId TerrorObjective = "TerrorObjective";

    /// <summary>
    /// Objective to complete after setting everyone to arrest.
    /// </summary>
    [DataField]
    public EntProtoId MassArrestObjective = "MassArrestObjective";

    /// <summary>
    /// Objective to complete after the spider charge detonates.
    /// </summary>
    [DataField]
    public EntProtoId SpiderChargeObjective = "SpiderChargeObjective";

    // Corvax-Wega-Ninja-start
    /// <summary>
    /// Objective to complete after hacking the cargo order console.
    /// </summary>
    [DataField]
    public EntProtoId CargoHackObjective = "CargoHackObjective";

    /// <summary>
    /// Objective to complete after stealing a borg.
    /// </summary>
    [DataField]
    public EntProtoId StealBorgObjective = "StealBorgObjective";

    /// <summary>
    /// Objective to complete after hacking the AI upload console.
    /// </summary>
    [DataField]
    public EntProtoId AiSabotageObjective = "AiSabotageObjective";
    // Corvax-Wega-Ninja-end

    /// <summary>
    /// Alert to show for suit power.
    /// </summary>
    [DataField]
    public ProtoId<AlertPrototype> SuitPowerAlert = "SuitPower";
}
