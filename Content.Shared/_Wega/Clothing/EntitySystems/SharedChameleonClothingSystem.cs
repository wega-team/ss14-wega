using Content.Shared.Clothing.Components;
using Content.Shared.Inventory;

namespace Content.Shared.Clothing.EntitySystems;

public abstract partial class SharedChameleonClothingSystem
{
    /// <summary>
    /// Forces <paramref name="uid"/> to display visuals from <paramref name="protoId"/> without
    /// WhitelistChameleon validation. Used by the ninja disguise system.
    /// Skips appearance/contraband/dirtable updates to avoid GenericVisualizer RSI conflicts.
    /// </summary>
    public void ForceApplyPrototype(EntityUid uid, string protoId, SlotFlags slot)
    {
        var comp = EnsureComp<ChameleonClothingComponent>(uid);
        comp.Slot = slot;
        comp.Default = protoId;
        comp.ShowVerb = false;
        UpdateVisuals(uid, comp, skipAppearance: true);
        Dirty(uid, comp);
    }

    /// <summary>
    /// Restores <paramref name="uid"/> to its original prototype visuals.
    /// Keeps <see cref="ChameleonClothingComponent"/> on the entity so the client-side
    /// <c>HandleState</c> → <c>UpdateVisuals</c> path can atomically restore both the world sprite
    /// and the equipped sprite without a same-tick RemComp race condition.
    /// </summary>
    public void ForceRemovePrototype(EntityUid uid)
    {
        if (!TryComp<ChameleonClothingComponent>(uid, out var comp))
            return;

        var protoId = MetaData(uid).EntityPrototype?.ID;
        if (protoId == null)
            return;

        comp.Default = protoId;
        UpdateVisuals(uid, comp, skipAppearance: true);
        Dirty(uid, comp);
    }
}
