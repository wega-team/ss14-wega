using Content.Server.Actions;
using Content.Shared.Resomi.Abilities.Hearing;

namespace Content.Server.Resomi.Abilities;

public sealed partial class ListenUpSkillSystem : SharedListenUpSkillSystem
{
    [Dependency] private ActionsSystem _actionsSystem = default!;

    [SubscribeLocalEvent]
    private void OnComponentInit(Entity<ListenUpSkillComponent> ent, ref MapInitEvent args)
    {
        _actionsSystem.AddAction(ent.Owner, ref ent.Comp.SwitchListenUpActionEntity, ent.Comp.SwitchListenUpAction, ent.Owner);
    }
}
