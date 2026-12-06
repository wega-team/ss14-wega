using Content.Shared.Body;
using Content.Shared.Cloning.Events;
using Robust.Shared.Prototypes;

namespace Content.Server.Cloning;

public sealed partial class CloningSystem
{
    public void SubscriptionsInitialize()
    {
        SubscribeLocalEvent<InitialBodyComponent, CloningEvent>(OnCloneInitialBody);
    }

    private void OnCloneInitialBody(Entity<InitialBodyComponent> ent, ref CloningEvent args)
    {
        if (!args.Settings.EventComponents.Contains(Factory.GetRegistration(ent.Comp.GetType()).Name))
            return;

        var cloneInitialBody = EnsureComp<InitialBodyComponent>(args.CloneUid);
        cloneInitialBody.Organs = new Dictionary<ProtoId<OrganCategoryPrototype>, EntProtoId<OrganComponent>>(ent.Comp.Organs);
        cloneInitialBody.Relationships = ent.Comp.Relationships is not null ? new Dictionary<ProtoId<OrganCategoryPrototype>, HashSet<ProtoId<OrganCategoryPrototype>>>(ent.Comp.Relationships) : null;
    }
}
