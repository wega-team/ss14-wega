using Robust.Shared.Containers;
using Robust.Shared.Serialization;

namespace Content.Shared._Wega.Ninja;

[RegisterComponent]
public sealed partial class MindScanMachineComponent : Component
{
    /// <summary>
    /// Slot that holds the patient currently loaded into the machine.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public ContainerSlot BodyContainer = default!;

    /// <summary>
    /// Whether the scan animation/sequence is currently running.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public bool Scanning;

    /// <summary>
    /// Set to true once the current occupant has been successfully scanned.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public bool ScanComplete;

    /// <summary>
    /// How long an inserted occupant is forced to sleep while inside the machine.
    /// </summary>
    [DataField]
    public TimeSpan SleepDuration = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Index into the scan-stage table; incremented on each <c>AdvanceScanStage</c> tick.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public int ScanStage;

    /// <summary>
    /// Earliest time the next scan stage can advance. Null when no scan is in progress.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public TimeSpan? NextStageTime;

    /// <summary>
    /// Entity that pressed the "Scan" button and started the current scan.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public EntityUid? ScanInitiator;

    /// <summary>
    /// Starts a scan: sets the state so the next <c>Update</c> tick fires the first stage.
    /// Does nothing if a scan is already in progress or no occupant is loaded — caller
    /// should guard against those and decide whether to play a "started" message.
    /// </summary>
    public void StartScan(EntityUid initiator, TimeSpan now)
    {
        Scanning = true;
        ScanStage = 0;
        NextStageTime = now;
        ScanInitiator = initiator;
    }

    /// <summary>
    /// Clears all transient scan state (progress, initiator, timer). Call on eject,
    /// on shutdown, and any time the machine resets to its idle state.
    /// </summary>
    public void ResetScanState()
    {
        Scanning = false;
        ScanComplete = false;
        ScanStage = 0;
        NextStageTime = null;
        ScanInitiator = null;
    }
}

[Serializable, NetSerializable]
public enum MindScanMachineVisuals : byte
{
    Status,
}

[Serializable, NetSerializable]
public enum MindScanMachineStatus : byte
{
    Open,
    Occupied,
}
