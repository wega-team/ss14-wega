using Content.Shared.Roles;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.StationRecords.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class StationRecordsJobSlotsComponent : Component
{
    [ViewVariables, AutoNetworkedField] public Dictionary<ProtoId<JobPrototype>, int?> Jobs = new();
}
