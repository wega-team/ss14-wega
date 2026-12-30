using Content.Shared.DisplacementMap;

namespace Content.Shared.Inventory;

public partial class InventorySystem
{
    public void SetDisplacement(Entity<InventoryComponent> ent, string slot, DisplacementData data)
    {
        ent.Comp.Displacements[slot] = data;
        Dirty(ent);
    }

    public void RemoveDisplacement(Entity<InventoryComponent> ent, string slot)
    {
        ent.Comp.Displacements.Remove(slot);
        Dirty(ent);
    }

    public void SetFemaleDisplacement(Entity<InventoryComponent> ent, string slot, DisplacementData data)
    {
        ent.Comp.FemaleDisplacements[slot] = data;
        Dirty(ent);
    }

    public void RemoveFemaleDisplacement(Entity<InventoryComponent> ent, string slot)
    {
        ent.Comp.FemaleDisplacements.Remove(slot);
        Dirty(ent);
    }

    public void SetMaleDisplacement(Entity<InventoryComponent> ent, string slot, DisplacementData data)
    {
        ent.Comp.MaleDisplacements[slot] = data;
        Dirty(ent);
    }

    public void RemoveMaleDisplacement(Entity<InventoryComponent> ent, string slot)
    {
        ent.Comp.MaleDisplacements.Remove(slot);
        Dirty(ent);
    }
}
