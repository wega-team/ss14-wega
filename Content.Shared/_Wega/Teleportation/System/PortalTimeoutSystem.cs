using Content.Shared.Teleportation.Components;
using Robust.Shared.GameStates;

namespace Content.Shared.Teleportation.Systems;

public sealed partial class PortalTimeoutSystem : EntitySystem
{
    [SubscribeLocalEvent]
    private void OnPortalTimeoutGetState(EntityUid uid, PortalTimeoutComponent component, ref ComponentGetStateAttemptEvent args)
    {
        if (component.EnteredPortal is { } portal && !Exists(portal))
            component.EnteredPortal = null;
    }
}

/// <summary>
/// Raised on an entity when it teleports through any linked portal, regardless of
/// whether PortalTimeoutComponent already existed on it.
/// </summary>
public sealed class EntityTeleportedFromPortalEvent : EntityEventArgs
{
    public readonly EntityUid EnteredPortal;

    public EntityTeleportedFromPortalEvent(EntityUid enteredPortal)
    {
        EnteredPortal = enteredPortal;
    }
}
