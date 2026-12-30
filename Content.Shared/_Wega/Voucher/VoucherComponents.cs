using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared.Voucher.Components;

[RegisterComponent]
public sealed partial class VoucherComponent : Component
{
    [DataField("typeVoucher", required: true)]
    public List<string> TypeVoucher = new();

    public SoundSpecifier SoundVend = new SoundPathSpecifier("/Audio/Machines/machine_vend.ogg");
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class VoucherCardComponent : Component
{
    [DataField("typeVoucher", required: true)]
    public string TypeVoucher;

    [DataField("kits", required: true)]
    public List<ProtoId<VoucherKitPrototype>> Kits = new();

    [DataField, AutoNetworkedField]
    public ProtoId<VoucherKitPrototype>? CurrentKit = default!;
}

[Prototype]
public sealed partial class VoucherKitPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField("name", required: true)]
    public string Name = string.Empty;

    [DataField("description")]
    public string Description = string.Empty;

    [DataField("items", required: true)]
    public List<KitItem> Items = new();

    [DataField("icon")]
    public SpriteSpecifier? Icon;
}

[DataRecord]
public sealed partial record KitItem
{
    [DataField]
    public EntProtoId Id { get; init; }

    [DataField]
    public int Amount { get; init; } = 1;
}
