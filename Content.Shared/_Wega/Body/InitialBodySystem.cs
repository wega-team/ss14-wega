using Robust.Shared.Prototypes;

namespace Content.Shared.Body;

public sealed partial class InitialBodySystem
{
    public void CopyComponent(Entity<InitialBodyComponent> source, EntityUid target)
    {
        var cloneInitialBody = EnsureComp<InitialBodyComponent>(target);
        cloneInitialBody.Organs = new Dictionary<ProtoId<OrganCategoryPrototype>, EntProtoId<OrganComponent>>(source.Comp.Organs);
        cloneInitialBody.Relationships = source.Comp.Relationships != null ? new Dictionary<ProtoId<OrganCategoryPrototype>, HashSet<ProtoId<OrganCategoryPrototype>>>(source.Comp.Relationships) : null;
    }

    public void CreateRelate(InitialBodyComponent comp, Dictionary<ProtoId<OrganCategoryPrototype>, EntityUid> organs)
    {
        if (comp.Relationships is null)
            return;

        foreach (var (partId, parentUid) in organs)
        {
            if (!comp.Relationships.TryGetValue(partId, out var children))
                continue;

            foreach (var childId in children)
            {
                if (!organs.TryGetValue(childId, out var childUid))
                    continue;

                _organRelation.Relate(parentUid, childUid);
            }
        }
    }
}
