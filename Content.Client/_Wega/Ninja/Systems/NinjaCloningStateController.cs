using Content.Client.StateController;
using Content.Client.StateController.States;
using Content.Shared.Ninja.Components;
using Robust.Client.Player;
using Robust.Shared.Player;

namespace Content.Client.Ninja.Systems;

/// <summary>
/// Watches the local player's <see cref="NinjaCloningComponent"/> and switches the client
/// into <see cref="NinjaCloningState"/> while <see cref="NinjaCloningComponent.InCapsule"/>
/// is true. Restores the previous state once the capsule ejects the clone.
/// </summary>
public sealed partial class NinjaCloningStateController : EntitySystem
{
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private StateControllerSystem _stateController = default!;

    [SubscribeLocalEvent]
    private void OnStateUpdated(EntityUid uid, NinjaCloningComponent comp, ref AfterAutoHandleStateEvent args)
    {
        if (_player.LocalEntity != uid)
            return;

        if (comp.InCapsule)
            _stateController.EnterState<NinjaCloningState>();
        else
            _stateController.ExitState();
    }

    [SubscribeLocalEvent]
    private void OnPlayerAttached(EntityUid uid, NinjaCloningComponent comp, LocalPlayerAttachedEvent args)
    {
        if (comp.InCapsule)
            _stateController.EnterState<NinjaCloningState>();
    }

    [SubscribeLocalEvent]
    private void OnPlayerDetached(EntityUid uid, NinjaCloningComponent comp, LocalPlayerDetachedEvent args)
    {
        _stateController.ExitState();
    }

    [SubscribeLocalEvent]
    private void OnShutdown(EntityUid uid, NinjaCloningComponent comp, ComponentShutdown args)
    {
        if (_player.LocalEntity == uid)
            _stateController.ExitState();
    }
}
