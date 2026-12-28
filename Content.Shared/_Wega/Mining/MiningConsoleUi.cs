using Content.Shared.Mining.Components;
using Robust.Shared.Serialization;

namespace Content.Shared.Mining;

[Serializable, NetSerializable]
public enum MiningConsoleUiKey
{
    Key,
}

[Serializable, NetSerializable]
public sealed partial class MiningConsoleBoundInterfaceState : BoundUserInterfaceState
{
    public float Credits;
    public float ResearchPoints;
    public MiningMode Mode;
    public bool GlobalActivation;
    public List<MiningServerData> Servers;

    public MiningConsoleBoundInterfaceState(
        float credits,
        float researchPoints,
        MiningMode mode,
        bool globalActivation,
        List<MiningServerData> servers)
    {
        Credits = credits;
        ResearchPoints = researchPoints;
        Mode = mode;
        GlobalActivation = globalActivation;
        Servers = servers;
    }
}

[Serializable, NetSerializable]
public sealed partial class MiningConsoleToggleServerActivationMessage : BoundUserInterfaceMessage
{
    public NetEntity ServerUid;

    public MiningConsoleToggleServerActivationMessage(NetEntity serverUid)
    {
        ServerUid = serverUid;
    }
}

[Serializable, NetSerializable]
public sealed partial class MiningConsoleChangeServerStageMessage : BoundUserInterfaceMessage
{
    public NetEntity ServerUid;
    public int Delta;

    public MiningConsoleChangeServerStageMessage(NetEntity serverUid, int delta)
    {
        ServerUid = serverUid;
        Delta = delta;
    }
}

[Serializable, NetSerializable]
public sealed partial class MiningConsoleChangeAllStagesMessage : BoundUserInterfaceMessage
{
    public int? Stage;
    public int Delta;

    public MiningConsoleChangeAllStagesMessage(int? stage, int delta)
    {
        Stage = stage;
        Delta = delta;
    }
}

[Serializable, NetSerializable]
public sealed partial class MiningConsoleToggleUpdateMessage : BoundUserInterfaceMessage
{
}

[Serializable, NetSerializable]
public sealed partial class MiningConsoleWithdrawMessage : BoundUserInterfaceMessage
{
}


[Serializable, NetSerializable]
public sealed record MiningServerData(
    NetEntity Uid,
    int Stage,
    float Temperature,
    bool IsBroken,
    bool IsActive,
    float Damage,
    float StoredCredits,
    float StoredResearch,
    MiningMode Mode
);

[Serializable, NetSerializable]
public sealed partial class MiningConsoleToggleServerModeMessage : BoundUserInterfaceMessage
{
    public NetEntity ServerUid;

    public MiningConsoleToggleServerModeMessage(NetEntity serverUid)
    {
        ServerUid = serverUid;
    }
}

[Serializable, NetSerializable]
public sealed partial class MiningConsoleSetGlobalModeMessage : BoundUserInterfaceMessage
{
    public MiningMode Mode;

    public MiningConsoleSetGlobalModeMessage(MiningMode mode)
    {
        Mode = mode;
    }
}

[Serializable, NetSerializable]
public sealed partial class MiningConsoleSetGlobalActivationMessage : BoundUserInterfaceMessage
{
    public bool Active;

    public MiningConsoleSetGlobalActivationMessage(bool active)
    {
        Active = active;
    }
}
