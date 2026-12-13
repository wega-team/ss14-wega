#nullable enable
using System.Collections.Generic;
using Content.Client.StationRecords;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.IntegrationTests.Tests.Interaction;
using Content.Server.Station.Systems;
using Content.Shared.Access;
using Content.Shared.Access.Components;
using Content.Shared.Access.Systems;
using Content.Shared.CCVar;
using Content.Shared.Maps;
using Content.Shared.Roles;
using Content.Shared.StationRecords;
using Content.Shared.StationRecords.Components;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Wega.StationRecords;

[TestOf(typeof(StationRecordsJobSlotsComponent))]
public sealed class StationRecordsJobSlotsTest : InteractionTest
{
    private const string StationMap = "StationRecordsJobSlotsTestMap";
    private const string ConsolePrototype = "ComputerStationRecords";
    private const string AccessCardPrototype = "StationRecordsJobSlotsTestCard";

    private static readonly ProtoId<JobPrototype> Janitor = "Janitor";
    private static readonly ProtoId<JobPrototype> HeadOfSecurity = "HeadOfSecurity";
    private static readonly ProtoId<JobPrototype> Captain = "Captain";
    private static readonly ProtoId<JobPrototype> Passenger = "Passenger";

    private static readonly ProtoId<AccessLevelPrototype> CaptainAccess = "Captain";
    private static readonly ProtoId<AccessLevelPrototype> HeadOfPersonnelAccess = "HeadOfPersonnel";

    [TestPrototypes]
    private const string Prototypes = $@"
- type: gameMap
  id: {StationMap}
  minPlayers: 0
  mapName: {StationMap}
  mapPath: /Maps/Test/empty.yml
  stations:
    Station:
      mapNameTemplate: {StationMap}
      stationProto: StandardNanotrasenStation
      components:
        - type: StationJobs
          availableJobs:
            Janitor: [3, 3]
            HeadOfSecurity: [1, 1]
            Captain: [1, 1]
            Passenger: [-1, -1]

- type: entity
  id: {AccessCardPrototype}
  components:
  - type: Item
  - type: Access
";

    [SidedDependency(Side.Server)] private ServerStationSystem _station = default!;
    [SidedDependency(Side.Server)] private ServerStationJobsSystem _stationJobs = default!;
    [SidedDependency(Side.Server)] private SharedAccessSystem _access = default!;

    private EntityUid _stationUid;

    [Test]
    [Description("Слоты консоли меняются с доступом капитана, не поднимаются выше числа карты и доходят до клиента.")]
    public async Task AdjustRespectsAccessAndLimits()
    {
        await SetupStation();
        await OpenConsole();
        await GiveAccess(CaptainAccess);

        await AssertSlots(Janitor, 3);

        await Adjust(Janitor, 1);
        await AssertSlots(Janitor, 3);

        await Adjust(Janitor, -1);
        await AssertSlots(Janitor, 2);

        await Adjust(Janitor, 1);
        await AssertSlots(Janitor, 3);

        await Adjust(HeadOfSecurity, -1);
        await AssertSlots(HeadOfSecurity, 0);
        await Client.WaitAssertion(() => Assert.That(GetJobRow(HeadOfSecurity).DecreaseJobSlot.Disabled, Is.True));

        await Adjust(HeadOfSecurity, -1);
        await AssertSlots(HeadOfSecurity, 0);

        await Adjust(HeadOfSecurity, 1);
        await AssertSlots(HeadOfSecurity, 1);

        await Adjust(HeadOfSecurity, 1);
        await AssertSlots(HeadOfSecurity, 1);

        await Adjust(Captain, -1);
        await AssertSlots(Captain, 1);
    }

    [Test]
    [Description("Без нужного доступа слоты не меняются.")]
    public async Task AdjustWithoutAccessIsDenied()
    {
        await SetupStation();
        await OpenConsole();

        await Adjust(Janitor, -1);
        await AssertSlots(Janitor, 3);
    }

    [Test]
    [Description("Собственный доступ сущности, как у ИИ и боргов, не засчитывается: нужна ID-карта.")]
    public async Task IntrinsicAccessIsIgnored()
    {
        await SetupStation();
        await OpenConsole();

        await Server.WaitPost(() =>
        {
            var access = SEntMan.EnsureComponent<AccessComponent>(SPlayer);
            _access.TrySetTags(SPlayer, [CaptainAccess, HeadOfPersonnelAccess], access);
        });

        await Adjust(Janitor, -1);
        await AssertSlots(Janitor, 3);
    }

    [Test]
    [Description("Слоты доходят до консоли, даже когда поздний заход запрещён.")]
    [EnsureCVar(Side.Server, typeof(CCVars), nameof(CCVars.GameDisallowLateJoins), true)]
    public async Task SlotsSyncWhenLateJoinDisallowed()
    {
        await SetupStation();
        await OpenConsole();
        await GiveAccess(HeadOfPersonnelAccess);

        await AssertSlots(Janitor, 3);

        await Adjust(Janitor, -1);
        await AssertSlots(Janitor, 2);
    }

    [Test]
    [Description("Слоты, изменённые в обход консоли, сами доходят до открытого окна.")]
    public async Task ExternalChangeUpdatesOpenConsole()
    {
        await SetupStation();
        await OpenConsole();

        await AssertSlots(Janitor, 3);

        await Server.WaitPost(() => _stationJobs.TryAdjustJobSlot(_stationUid, Janitor, -2));
        await RunTicks(15);

        await AssertSlots(Janitor, 1);
    }

    [Test]
    [Description("Бесконечная профессия показывается как ∞ с выключенными кнопками и не меняется.")]
    public async Task UnlimitedJobCannotBeAdjusted()
    {
        await SetupStation();
        await OpenConsole();
        await GiveAccess(CaptainAccess);

        await Adjust(Passenger, -1);

        await Server.WaitAssertion(() =>
        {
            Assert.That(_stationJobs.TryGetJobSlot(_stationUid, Passenger, out var slots), Is.True);
            Assert.That(slots, Is.Null);
        });

        await Client.WaitAssertion(() =>
        {
            var row = GetJobRow(Passenger);
            Assert.That(row.JobAmount.Text, Is.EqualTo("∞"));
            Assert.That(row.DecreaseJobSlot.Disabled, Is.True);
            Assert.That(row.IncreaseJobSlot.Disabled, Is.True);
        });
    }

    [Test]
    [Description("Консоль без компонента слотов прячет список профессий целиком.")]
    public async Task ConsoleWithoutJobSlotsHidesList()
    {
        await SetupStation();
        await OpenConsole(withJobSlots: false);

        await Client.WaitAssertion(() =>
        {
            var window = GetWindow<GeneralStationRecordConsoleWindow>();
            var scroll = GetControlFromField<ScrollContainer>("JobListingScroll", window);
            Assert.That(scroll.Visible, Is.False);
        });
    }

    private async Task SetupStation()
    {
        await Server.WaitPost(() =>
        {
            var map = SProtoMan.Index<GameMapPrototype>(StationMap);
            _stationUid = _station.InitializeNewStation(map.Stations["Station"], null, StationMap, map);
            _station.AddGridToStation(_stationUid, MapData.Grid.Owner);
        });
    }

    private async Task GiveAccess(params ProtoId<AccessLevelPrototype>[] tags)
    {
        var card = await PlaceInHands(AccessCardPrototype);
        await Server.WaitPost(() =>
        {
            var uid = SEntMan.GetEntity(card);
            _access.TrySetTags(uid, tags, SEntMan.GetComponent<AccessComponent>(uid));
        });
    }

    private async Task OpenConsole(bool withJobSlots = true)
    {
        await SpawnTarget(ConsolePrototype);

        if (!withJobSlots)
            await Server.WaitPost(() => SEntMan.RemoveComponent<StationRecordsJobSlotsComponent>(STarget!.Value));

        ToggleNeedPower();
        await RunTicks(5);
        await Interact();
        await RunTicks(5);
    }

    private async Task Adjust(ProtoId<JobPrototype> job, int amount)
    {
        await SendBui(GeneralStationRecordConsoleKey.Key, new AdjustStationJobMsg(job, amount));
    }

    private async Task AssertSlots(ProtoId<JobPrototype> job, int expected)
    {
        await Server.WaitAssertion(() =>
        {
            Assert.That(_stationJobs.TryGetJobSlot(_stationUid, job, out var slots), Is.True);
            Assert.That(slots, Is.EqualTo(expected), $"Сервер: слоты {job}");
        });

        await Client.WaitAssertion(() =>
        {
            var jobSlots = CEntMan.GetComponent<StationRecordsJobSlotsComponent>(CTarget!.Value);
            Assert.That(jobSlots.Jobs.GetValueOrDefault(job), Is.EqualTo(expected), $"Клиент: слоты {job}");

            Assert.That(GetJobRow(job).JobAmount.Text, Is.EqualTo(expected.ToString()), $"Окно: слоты {job}");
        });
    }

    private JobRow GetJobRow(ProtoId<JobPrototype> job)
    {
        var window = GetWindow<GeneralStationRecordConsoleWindow>();
        var listing = GetControlFromField<BoxContainer>("JobListing", window);
        return GetControlFromChildren<JobRow>(r => r.Job == job.Id, listing);
    }
}
