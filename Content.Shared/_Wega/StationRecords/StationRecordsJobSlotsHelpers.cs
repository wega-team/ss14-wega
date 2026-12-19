using Content.Shared.Roles;
using Robust.Shared.Prototypes;

namespace Content.Shared.StationRecords;

public static class StationRecordsJobSlotsHelpers
{
    public static bool SameJobs(IReadOnlyDictionary<ProtoId<JobPrototype>, int?>? first, IReadOnlyDictionary<ProtoId<JobPrototype>, int?>? second)
    {
        if (first == null || second == null)
            return first == null && second == null;

        if (first.Count != second.Count)
            return false;

        foreach (var (job, slots) in first)
        {
            if (!second.TryGetValue(job, out var other) || other != slots)
                return false;
        }

        return true;
    }
}
