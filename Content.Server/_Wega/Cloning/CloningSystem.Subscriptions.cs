using Content.Shared.Body;
using Content.Shared.Cloning.Events;

namespace Content.Server.Cloning;

public sealed partial class CloningSystem
{
    [Dependency] private InitialBodySystem _initBody = default!;
    public void SubscriptionsInitialize()
    {
        SubscribeLocalEvent<InitialBodyComponent, CloningEvent>(OnCloneInitialBody);
    }

    private void OnCloneInitialBody(Entity<InitialBodyComponent> ent, ref CloningEvent args)
    {
        if (!args.Settings.EventComponents.Contains(Factory.GetRegistration(ent.Comp.GetType()).Name))
            return;

        _initBody.CopyComponent(ent, args.CloneUid);
    }
}
