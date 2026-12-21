using Content.Shared.Containers.ItemSlots;
using Content.Shared.FixedPoint;
using Content.Shared.Lavaland.Components;
using Content.Shared.Whitelist;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;

namespace Content.Shared.Lavaland;

public sealed partial class UtilityVendorSystem : EntitySystem
{
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private ItemSlotsSystem _itemSlots = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        SubscribeLocalEvent<UtilityVendorComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<UtilityVendorComponent, BoundUIOpenedEvent>(UpdateUiState);
        SubscribeLocalEvent<UtilityVendorComponent, EntInsertedIntoContainerMessage>(UpdateUiState);
        SubscribeLocalEvent<UtilityVendorComponent, EntRemovedFromContainerMessage>(UpdateUiState);
        SubscribeLocalEvent<UtilityVendorComponent, UtilityVendorPurchaseMessage>(OnPurchaseMessage);
    }

    private void OnMapInit(EntityUid uid, UtilityVendorComponent component, MapInitEvent args)
    {
        var itemSlots = EnsureComp<ItemSlotsComponent>(uid);
        if (!_itemSlots.TryGetSlot((uid, itemSlots), UtilityVendorComponent.VendorSlotId, out var slot))
        {
            slot = new ItemSlot();
            _itemSlots.AddItemSlot((uid, itemSlots), UtilityVendorComponent.VendorSlotId, slot);

            slot.Whitelist = new EntityWhitelist
            {
                Components = new[] { "PointsCard" }
            };
        }

        component.CardSlot = slot;
    }

    private void UpdateUiState<T>(EntityUid uid, UtilityVendorComponent component, ref T ev)
    {
        UpdateUI(uid, component);
    }

    private void OnPurchaseMessage(EntityUid uid, UtilityVendorComponent component, UtilityVendorPurchaseMessage args)
    {
        TryPurchaseItem((uid, component), args.ItemId);
    }

    private bool TryPurchaseItem(Entity<UtilityVendorComponent?> ent, string itemId)
    {
        if (!Resolve(ent.Owner, ref ent.Comp))
            return false;

        if (ent.Comp.CardSlot.Item is not { } card || !TryComp<PointsCardComponent>(card, out var pointsCard))
            return false;

        var price = FindItemPrice(itemId, ent.Comp);
        if (price == null || pointsCard.Points < price)
            return false;

        pointsCard.Points -= price.Value;
        Dirty(card, pointsCard);

        UpdateUI(ent.Owner, ent.Comp);

        SpawnAtPosition(itemId, Transform(ent).Coordinates);
        _audio.PlayPvs(ent.Comp.SoundVend, ent.Owner);

        return true;
    }

    private FixedPoint2? FindItemPrice(string itemId, UtilityVendorComponent component)
    {
        foreach (var categoryId in component.Categories)
        {
            if (!ProtoMan.TryIndex(categoryId, out var category))
                continue;

            if (category.InventoryTemplate.TryGetValue(itemId, out var price))
                return price;
        }

        return null;
    }

    private void UpdateUI(EntityUid uid, UtilityVendorComponent component)
    {
        var points = component.CardSlot.Item != null
            ? CompOrNull<PointsCardComponent>(component.CardSlot.Item)?.Points ?? FixedPoint2.Zero
            : FixedPoint2.Zero;

        var categoriesData = new List<CategoryData>();
        foreach (var categoryId in component.Categories)
        {
            if (!ProtoMan.TryIndex(categoryId, out var category))
                continue;

            categoriesData.Add(new CategoryData(
                category.ID,
                category.Name,
                category.Priority,
                category.Icon,
                category.InventoryTemplate
            ));
        }

        categoriesData.Sort((a, b) => a.Priority.CompareTo(b.Priority));

        var state = new UtilityVendorBoundUserInterfaceState(points, categoriesData);
        _ui.SetUiState(uid, UtilityVendorUiKey.Key, state);
    }
}
