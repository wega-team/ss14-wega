using Content.Server.Objectives.Components;
using Content.Shared.CriminalRecords;
using Content.Shared.Mind;
using Content.Shared.Objectives.Components;
using Content.Shared.Security;
using Content.Shared.StationRecords;
using Content.Shared.StationRecords.Components;
using Content.Shared.StationRecords.Systems;

namespace Content.Server.Objectives.Systems;

/// <summary>
/// Progress handler for <see cref="NinjaFrameConditionComponent"/>.
/// Complete when the target has any non-None criminal record status.
/// </summary>
public sealed partial class NinjaFrameConditionSystem : EntitySystem
{
    [Dependency] private StationRecordsSystem _stationRecords = default!;
    [Dependency] private TargetObjectiveSystem _target = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<NinjaFrameConditionComponent, ObjectiveGetProgressEvent>(OnGetProgress);
    }

    private void OnGetProgress(EntityUid uid, NinjaFrameConditionComponent comp, ref ObjectiveGetProgressEvent args)
    {
        if (!_target.GetTarget(uid, out var targetMind))
            return;

        if (!TryComp<MindComponent>(targetMind, out var mind) || mind.CharacterName == null)
            return;

        var targetName = mind.CharacterName;
        var query = EntityQueryEnumerator<StationRecordsComponent>();
        while (query.MoveNext(out var station, out var records))
        {
            var recordId = _stationRecords.GetRecordByName((station, records), targetName);
            if (recordId == null)
                continue;

            var key = new StationRecordKey(recordId.Value, station);
            if (!_stationRecords.TryGetRecord<CriminalRecord>(key, out var record, records))
                continue;

            if (record.Status != SecurityStatus.None)
            {
                args.Progress = 1f;
                return;
            }
        }

        args.Progress = 0f;
    }
}
