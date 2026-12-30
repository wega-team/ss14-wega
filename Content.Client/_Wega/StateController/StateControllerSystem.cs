using Robust.Client.State;

namespace Content.Client.StateController;

/// <summary>
/// Generic client state switcher with previous-state memory.
/// <para>
/// <see cref="EnterState{T}"/> pushes the currently active state and switches to T.
/// <see cref="ExitState"/> pops the most recent entry and restores its previous state,
/// but only if the client is still in the state that was entered. If another system
/// switched us away in the meantime (round end, lobby, disconnect, etc.), the entry
/// is discarded without restoring anything.
/// </para>
/// <para>
/// The history is a stack so callers can nest: enter A, enter B from A, exit B returns
/// to A, exit A returns to the original state.
/// </para>
/// </summary>
public sealed partial class StateControllerSystem : EntitySystem
{
    [Dependency] private IStateManager _stateManager = default!;

    private readonly Stack<StateTransition> _history = new();

    /// <summary>
    /// Switches to <typeparamref name="T"/> and remembers the previous state for a later
    /// <see cref="ExitState"/>. No-op if the client is already in T.
    /// </summary>
    public bool EnterState<T>() where T : State
    {
        var current = CurrentStateType;
        if (current == typeof(T))
            return false;

        _history.Push(new StateTransition(typeof(T), current));
        _stateManager.RequestStateChange(typeof(T));
        return true;
    }

    /// <summary>
    /// Restores the state that was active before the most recent
    /// <see cref="EnterState{T}"/>. Returns false if there is nothing to exit, or if
    /// another system already switched us out of the entered state.
    /// </summary>
    public bool ExitState()
    {
        if (_history.Count == 0)
            return false;

        var transition = _history.Pop();

        // Only restore if we're actually in the state we entered. If another system
        // (round end, lobby, disconnect, admin force-change) switched us away, leave
        // their state alone and discard the entry.
        if (CurrentStateType != transition.Entered)
            return false;

        if (transition.Previous == null)
            return false;

        _stateManager.RequestStateChange(transition.Previous);
        return true;
    }

    /// <summary>
    /// Exits all nested states, returning to the state that was active before the
    /// outermost <see cref="EnterState{T}"/> call. Discards any entries that no longer
    /// match the current state along the way.
    /// </summary>
    public bool ExitAll()
    {
        while (_history.Count > 0)
        {
            var transition = _history.Pop();
            if (CurrentStateType != transition.Entered)
                continue;

            if (transition.Previous != null)
            {
                _stateManager.RequestStateChange(transition.Previous);
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// True if the client is currently in state <typeparamref name="T"/>.
    /// </summary>
    public bool IsInState<T>() where T : State => CurrentStateType == typeof(T);

    /// <summary>
    /// Type of the currently active state, or null if no state is active yet.
    /// </summary>
    public Type? CurrentStateType => _stateManager.CurrentState.GetType();

    private sealed record StateTransition(Type Entered, Type? Previous);
}
