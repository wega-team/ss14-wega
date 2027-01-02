using Content.Shared.Mining;
using Robust.Client.UserInterface;

namespace Content.Client._Wega.Mining;

public sealed partial class MiningConsoleBoundInterface : BoundUserInterface
{
    [ViewVariables]
    private MiningConsoleWindow? _window;

    public MiningConsoleBoundInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey) { }

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<MiningConsoleWindow>();

        _window.ModeChangePressed += mode =>
            SendMessage(new MiningConsoleSetGlobalModeMessage(mode));

        _window.ActivationChangePressed += active =>
            SendMessage(new MiningConsoleSetGlobalActivationMessage(active));

        _window.ToggleUpdateRequested += () =>
            SendMessage(new MiningConsoleToggleUpdateMessage());

        _window.ToggleWithdrawPressed += () =>
            SendMessage(new MiningConsoleWithdrawMessage());

        _window.ToggleServerActivationPressed += (serverUid) =>
            SendMessage(new MiningConsoleToggleServerActivationMessage(serverUid));

        _window.ServerStageChangePressed += (serverUid, delta) =>
            SendMessage(new MiningConsoleChangeServerStageMessage(serverUid, delta));

        _window.AllStagesChangePressed += (stage, delta) =>
            SendMessage(new MiningConsoleChangeAllStagesMessage(stage, delta));

        _window.ServerModeTogglePressed += uid =>
            SendMessage(new MiningConsoleToggleServerModeMessage(uid));
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is MiningConsoleBoundInterfaceState cast)
            _window?.UpdateState(cast);
    }
}
