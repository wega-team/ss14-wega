using Robust.Shared.GameStates;

namespace Content.Shared.Ninja.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class NinjaCloneVisualComponent : Component
{
    [ViewVariables(VVAccess.ReadOnly), AutoNetworkedField]
    public EntityUid NinjaUid;
}
