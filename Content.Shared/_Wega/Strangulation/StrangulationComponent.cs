using Content.Shared.Alert;
using Content.Shared.Damage;
using Content.Shared.DoAfter;
using Robust.Shared.Prototypes;

namespace Content.Shared.Strangulation;

[RegisterComponent]
public sealed partial class StrangulationComponent : Component
{
    [ViewVariables(VVAccess.ReadOnly)]
    public EntityUid? Strangler;

    [ViewVariables(VVAccess.ReadOnly)]
    public DoAfterId? DoAfterId;

    [ViewVariables(VVAccess.ReadOnly)]
    public DoAfterId? BreakFreeDoAfterId;

    [ViewVariables]
    public bool Cancelled;

    [ViewVariables]
    public bool IsStrangledGarrotte;

    [DataField(required: true)]
    public DamageSpecifier Damage = default!;

    [DataField]
    public ProtoId<AlertPrototype> StrangledAlert = "StrangledAlert";

    /// <summary>
    /// Next time asphyxiation damage is applied.
    /// </summary>
    public TimeSpan NextDamageTime;
}
