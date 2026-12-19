using Content.Shared.StationRecords;
using Content.Shared.StationRecords.Components;

namespace Content.Client.StationRecords;

public sealed partial class GeneralStationRecordConsoleSystem
{
    [SubscribeLocalEvent]
    private void OnJobSlotsHandleState(Entity<StationRecordsJobSlotsComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        if (_ui.TryGetOpenUi<GeneralStationRecordConsoleBoundUserInterface>(ent.Owner, GeneralStationRecordConsoleKey.Key, out var bui))
            bui.UpdateJobs();
    }
}
