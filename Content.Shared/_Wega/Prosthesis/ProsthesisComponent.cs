using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared.Prosthesis;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class ProsthesisComponent : Component
{
    [DataField, AutoNetworkedField]
    public Color Color = Color.White;
    [DataField, AutoNetworkedField]
    public bool Synchronization = true;
}

[Serializable, NetSerializable]
public enum ProsthesisUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public sealed class ProsthesisColorMessage : BoundUserInterfaceMessage
{
    public readonly Color Color;
    public ProsthesisColorMessage(Color color)
    {
        Color = color;
    }
}

[Serializable, NetSerializable]
public sealed class ProsthesisSynchronizationMessage : BoundUserInterfaceMessage
{
    public readonly bool Synchronization;

    public ProsthesisSynchronizationMessage(bool synchronization)
    {
        Synchronization = synchronization;
    }
}

[Serializable, NetSerializable]
public sealed class ProsthesisBoundUserInterfaceState : BoundUserInterfaceState
{
    public Color Color;
    public bool Synchronization;

    public ProsthesisBoundUserInterfaceState(Color color, bool synchronization)
    {
        Color = color;
        Synchronization = synchronization;
    }
}