using Content.Shared.FixedPoint;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Utility;

namespace Content.Shared.Lavaland;

[Serializable, NetSerializable]
public enum UtilityVendorUiKey : byte
{
    Key
}

[Serializable, NetSerializable]
public sealed partial class CategoryData
{
    public string Id { get; set; }
    public string Name { get; set; }
    public int Priority { get; set; }
    public SpriteSpecifier Icon { get; set; }
    public Dictionary<EntProtoId, FixedPoint2> Inventory { get; set; }

    public CategoryData(string id, string name, int priority, SpriteSpecifier icon, Dictionary<EntProtoId, FixedPoint2> inventory)
    {
        Id = id;
        Name = name;
        Priority = priority;
        Icon = icon;
        Inventory = inventory;
    }
}

[Serializable, NetSerializable]
public sealed partial class UtilityVendorBoundUserInterfaceState : BoundUserInterfaceState
{
    public readonly FixedPoint2 Points;
    public readonly List<CategoryData> Categories;

    public UtilityVendorBoundUserInterfaceState(FixedPoint2 points, List<CategoryData> categories)
    {
        Points = points;
        Categories = categories;
    }
}

[Serializable, NetSerializable]
public sealed partial class UtilityVendorPurchaseMessage : BoundUserInterfaceMessage
{
    public readonly string ItemId;

    public UtilityVendorPurchaseMessage(string itemId)
    {
        ItemId = itemId;
    }
}
