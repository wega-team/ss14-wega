namespace Content.Shared.Mining.Components;

[RegisterComponent]
public sealed partial class MiningConsoleComponent : Component
{
    [ViewVariables]
    public List<EntityUid> LinkedServers = new();

    [ViewVariables(VVAccess.ReadWrite)]
    public MiningMode GlobalMode = MiningMode.Credits;

    [ViewVariables(VVAccess.ReadWrite)]
    public bool GlobalActivation;

}
