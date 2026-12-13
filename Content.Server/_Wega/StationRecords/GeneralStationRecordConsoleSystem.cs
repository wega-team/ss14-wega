using Content.Server.Station.Events;
using Content.Server.Station.Systems;
using Content.Shared.Access;
using Content.Shared.Access.Systems;
using Content.Shared.GameTicking.Components;
using Content.Shared.GameTicking.Rules.Components;
using Content.Shared.Popups;
using Content.Shared.Roles;
using Content.Shared.Station.Components;
using Content.Shared.StationRecords;
using Content.Shared.StationRecords.Components;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server.StationRecords;

public sealed partial class GeneralStationRecordConsoleSystem
{
    [Dependency] private ServerStationJobsSystem _stationJobs = default!;
    [Dependency] private AccessReaderSystem _accessReader = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;
    [Dependency] private IGameTiming _timing = default!;

    private static readonly SoundSpecifier DenySound = new SoundPathSpecifier("/Audio/Effects/Cargo/buzz_sigh.ogg");
    private static readonly TimeSpan WarLockDuration = TimeSpan.FromMinutes(40);

    private static readonly ProtoId<AccessLevelPrototype> CentralCommandAccess = "CentralCommand";
    private static readonly ProtoId<AccessLevelPrototype> CaptainAccess = "Captain";
    private static readonly ProtoId<AccessLevelPrototype> HeadOfPersonnelAccess = "HeadOfPersonnel";

    private static readonly HashSet<ProtoId<JobPrototype>> CentralCommandJobs =
    [
        "Captain", "IAA", "BlueShieldOfficer",
    ];

    private static readonly HashSet<ProtoId<JobPrototype>> HeadJobs =
    [
        "ChiefEngineer", "ChiefMedicalOfficer", "HeadOfPersonnel",
        "HeadOfSecurity", "ResearchDirector", "Quartermaster",
    ];

    [SubscribeLocalEvent]
    private void OnStationJobsUpdated(ref StationJobsUpdatedEvent args)
    {
        var query = EntityQueryEnumerator<StationRecordsJobSlotsComponent>();
        while (query.MoveNext(out var uid, out var slots))
        {
            if (_ui.IsUiOpen(uid, GeneralStationRecordConsoleKey.Key))
                UpdateJobSlots((uid, slots));
        }
    }

    [SubscribeLocalEvent]
    private void OnUiOpened(Entity<StationRecordsJobSlotsComponent> ent, ref BoundUIOpenedEvent args)
    {
        if (!GeneralStationRecordConsoleKey.Key.Equals(args.UiKey))
            return;

        UpdateJobSlots(ent);
    }

    [SubscribeLocalEvent]
    private void OnAdjustJob(Entity<StationRecordsJobSlotsComponent> ent, ref AdjustStationJobMsg args)
    {
        if (args.Amount is not (1 or -1))
            return;

        var user = args.Actor;

        if (!HasAdjustAccess(user, args.Job))
        {
            Deny(ent, user, "general-station-record-console-access-denied");
            return;
        }

        if (IsWarLocked())
        {
            Deny(ent, user, "general-station-record-console-error");
            return;
        }

        if (StationSys.GetOwningStation(ent) is not { } station
            || !TryComp<StationJobsComponent>(station, out var stationJobs)
            || !_stationJobs.TryGetJobSlot(station, args.Job, out var slots, stationJobs)
            || slots is not { } current)
            return;

        if (args.Amount < 0 && current == 0)
            return;

        if (args.Amount > 0 && current + args.Amount > (_stationJobs.GetSetupLateJoinSlots(station, args.Job, stationJobs) ?? int.MaxValue))
        {
            Deny(ent, user, "general-station-record-console-job-slot-limit");
            return;
        }

        _stationJobs.TryAdjustJobSlot(station, args.Job, args.Amount, clamp: true, stationJobs: stationJobs);
    }

    private void UpdateJobSlots(Entity<StationRecordsJobSlotsComponent> ent)
    {
        IReadOnlyDictionary<ProtoId<JobPrototype>, int?> jobs = new Dictionary<ProtoId<JobPrototype>, int?>();
        if (StationSys.GetOwningStation(ent) is { } station && TryComp<StationJobsComponent>(station, out var stationJobs))
            jobs = _stationJobs.GetJobs(station, stationJobs);

        if (StationRecordsJobSlotsHelpers.SameJobs(ent.Comp.Jobs, jobs))
            return;

        ent.Comp.Jobs = new Dictionary<ProtoId<JobPrototype>, int?>(jobs);
        Dirty(ent);
    }

    private bool IsWarLocked()
    {
        var query = EntityQueryEnumerator<NukeopsRuleComponent, ActiveGameRuleComponent>();
        while (query.MoveNext(out var nukeops, out _))
        {
            if (nukeops.WarDeclaredTime is { } declared && _timing.CurTime < declared + WarLockDuration)
                return true;
        }

        return false;
    }

    private bool HasAdjustAccess(EntityUid user, ProtoId<JobPrototype> job)
    {
        var items = _accessReader.FindPotentialAccessItems(user);
        items.Remove(user);
        var tags = _accessReader.FindAccessTags(user, items);

        if (CentralCommandJobs.Contains(job))
            return tags.Contains(CentralCommandAccess);

        if (HeadJobs.Contains(job))
            return tags.Contains(CaptainAccess);

        return tags.Contains(CaptainAccess) || tags.Contains(HeadOfPersonnelAccess);
    }

    private void Deny(EntityUid console, EntityUid user, string message)
    {
        _audio.PlayPvs(DenySound, console);
        _popup.PopupCursor(Loc.GetString(message), user);
    }
}
