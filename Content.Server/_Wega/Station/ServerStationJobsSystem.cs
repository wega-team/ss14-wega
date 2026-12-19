using Content.Shared.Roles;
using Content.Shared.Station.Components;
using Robust.Shared.Prototypes;

namespace Content.Server.Station.Systems;

public sealed partial class ServerStationJobsSystem
{
    public int? GetSetupLateJoinSlots(EntityUid station, ProtoId<JobPrototype> job, StationJobsComponent? stationJobs = null)
    {
        if (!Resolve(station, ref stationJobs)
            || !stationJobs.SetupAvailableJobs.TryGetValue(job, out var setup)
            || setup.Length < 2)
            return 0;

        return setup[1] < 0 ? null : setup[1];
    }
}
