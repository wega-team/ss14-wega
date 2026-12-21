using Content.Shared.Doors.Components;
using Robust.Shared.GameStates;

namespace Content.Shared.Doors.Systems;

public abstract partial class SharedDoorSystem
{
    [SubscribeLocalEvent]
    private void OnDoorGetState(EntityUid uid, DoorComponent component, ref ComponentGetStateAttemptEvent args)
    {
        if (component.CurrentlyCrushing.Count > 0)
        {
            component.CurrentlyCrushing.RemoveWhere(e => !Exists(e));
        }
    }
}
