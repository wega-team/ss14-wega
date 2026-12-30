using Content.Server.Power.Components;
using Content.Server.Research.Disk;
using Content.Server.Stack;
using Content.Shared.Audio;
using Content.Shared.Mining;
using Content.Shared.Mining.Components;
using Content.Shared.Stacks;
using Robust.Server.GameObjects;
using Robust.Shared.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.DeviceConfigurator;
using Content.Shared.DeviceConfigurator.Systems;

namespace Content.Server.Mining;

public sealed partial class MiningConsoleSystem : EntitySystem
{
    [Dependency] private SharedAmbientSoundSystem _ambient = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private StackSystem _stack = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private DeviceListSystem _deviceList = default!;

    private static readonly ProtoId<StackPrototype> Credit = "Credit";
    private static readonly EntProtoId Disk = "ResearchDisk";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MiningConsoleComponent, BoundUIOpenedEvent>(OnUIOpened);
        SubscribeLocalEvent<MiningConsoleComponent, MiningConsoleToggleServerActivationMessage>(OnToggleServerActivation);
        SubscribeLocalEvent<MiningConsoleComponent, MiningConsoleChangeServerStageMessage>(OnChangeServerStage);
        SubscribeLocalEvent<MiningConsoleComponent, MiningConsoleChangeAllStagesMessage>(OnChangeAllStages);
        SubscribeLocalEvent<MiningConsoleComponent, MiningConsoleSetGlobalActivationMessage>(OnSetGlobalActivation);
        SubscribeLocalEvent<MiningConsoleComponent, MiningConsoleSetGlobalModeMessage>(OnSetGlobalMode);
        SubscribeLocalEvent<MiningConsoleComponent, MiningConsoleToggleUpdateMessage>(OnUpdate);
        SubscribeLocalEvent<MiningConsoleComponent, MiningConsoleWithdrawMessage>(OnWithdraw);
        SubscribeLocalEvent<MiningConsoleComponent, DeviceListUpdateEvent>(OnDeviceListUpdate);
        SubscribeLocalEvent<MiningConsoleComponent, MiningConsoleToggleServerModeMessage>(OnToggleServerMode);
    }

    private void OnUIOpened(Entity<MiningConsoleComponent> entity, ref BoundUIOpenedEvent args)
    {
        UpdateUi(entity);
    }

    private void OnToggleServerActivation(Entity<MiningConsoleComponent> entity, ref MiningConsoleToggleServerActivationMessage args)
    {
        var serverUid = GetEntity(args.ServerUid);
        if (!entity.Comp.LinkedServers.Contains(serverUid))
            return;
        ToggleServerActivation(entity.Owner, serverUid);
        UpdateUi(entity);
    }

    private void OnSetGlobalMode(Entity<MiningConsoleComponent> entity, ref MiningConsoleSetGlobalModeMessage args)
    {
        SwitchGlobalMode(entity, args.Mode);
    }
    private void OnChangeServerStage(Entity<MiningConsoleComponent> entity, ref MiningConsoleChangeServerStageMessage args)
    {
        var serverUid = GetEntity(args.ServerUid);
        if (!entity.Comp.LinkedServers.Contains(serverUid))
            return;
        if (TryComp<MiningServerComponent>(serverUid, out var server))
        {
            var newStage = Math.Clamp(server.MiningStage + args.Delta, 1, 3);
            SetServerStage(serverUid, newStage);
            UpdateUi(entity);
        }
    }

    private void OnChangeAllStages(Entity<MiningConsoleComponent> entity, ref MiningConsoleChangeAllStagesMessage args)
    {
        foreach (var serverUid in entity.Comp.LinkedServers)
        {
            if (!TryComp<MiningServerComponent>(serverUid, out var server))
                continue;

            var target = args.Stage ?? server.MiningStage + args.Delta;
            SetServerStage(serverUid, target, server);
        }

        UpdateUi(entity);
    }

    private void OnUpdate(Entity<MiningConsoleComponent> entity, ref MiningConsoleToggleUpdateMessage arg)
        => UpdateUi(entity);

    private void OnWithdraw(Entity<MiningConsoleComponent> entity, ref MiningConsoleWithdrawMessage args)
    {
        float credits = 0f;
        float research = 0f;

        foreach (var serverUid in entity.Comp.LinkedServers)
        {
            if (!TryComp<MiningServerComponent>(serverUid, out var server))
                continue;

            credits += server.StoredCredits;
            research += server.StoredResearch;
            server.StoredCredits = 0f;
            server.StoredResearch = 0f;
        }

        if (credits >= 1)
            _stack.SpawnAtPosition((int)credits, Credit, Transform(entity).Coordinates);

        if (research >= 1)
        {
            var disk = SpawnAtPosition(Disk, Transform(entity).Coordinates);
            EnsureComp<ResearchDiskComponent>(disk).Points = (int)research;
        }

        UpdateUi(entity);
    }

    public void UpdateUi(Entity<MiningConsoleComponent> entity)
    {
        var servers = new List<MiningServerData>();
        float credits = 0f, research = 0f;

        foreach (var serverUid in entity.Comp.LinkedServers)
        {
            if (!TryComp<MiningServerComponent>(serverUid, out var server))
                continue;

            credits += server.StoredCredits;
            research += server.StoredResearch;

            servers.Add(new MiningServerData(
                GetNetEntity(serverUid),
                server.MiningStage,
                server.CurrentTemperature,
                server.IsBroken,
                server.IsActive,
#pragma warning disable CS0618
                (float) _damageable.GetTotalDamage(serverUid),
#pragma warning restore CS0618
                server.StoredCredits,
                server.StoredResearch,
                server.Mode
            ));
        }

        var mode = entity.Comp.GlobalMode;
        var globalActivation = entity.Comp.GlobalActivation;

        var state = new MiningConsoleBoundInterfaceState(
            credits,
            research,
            mode,
            globalActivation,
            servers
        );

        _ui.SetUiState(entity.Owner, MiningConsoleUiKey.Key, state);
    }

    public void SwitchGlobalMode(EntityUid console, MiningMode mode)
    {
        if (!TryComp<MiningConsoleComponent>(console, out var miningConsole))
            return;

        miningConsole.GlobalMode = mode;
        foreach (var serverUid in miningConsole.LinkedServers)
        {
            if (TryComp<MiningServerComponent>(serverUid, out var server))
                server.Mode = mode;
        }
        UpdateUi((console, miningConsole));
    }

    public void SetServerStage(EntityUid uid, int stage, MiningServerComponent? comp = null)
    {
        if (!Resolve(uid, ref comp))
            return;

        comp.MiningStage = Math.Clamp(stage, 1, 3);
        if (TryComp<PowerConsumerComponent>(uid, out var consumer))
            consumer.DrawRate = comp.ActualPowerConsumption;

        UpdateAppearance(uid, comp);
    }

    public void SetGlobalActivation(EntityUid console, bool activate)
    {
        if (!TryComp<MiningConsoleComponent>(console, out var miningConsole))
            return;

        miningConsole.GlobalActivation = activate;
        foreach (var serverUid in miningConsole.LinkedServers)
        {
            if (!TryComp<MiningServerComponent>(serverUid, out var server) || server.IsBroken)
                continue;

            if (activate)
            {
                server.IsActive = true;
                _ambient.SetAmbience(serverUid, true);
            }
            else
            {
                server.IsActive = false;
                _ambient.SetAmbience(serverUid, false);
            }

            UpdateAppearance(serverUid, server);
        }

        UpdateUi((console, miningConsole));
    }

    private void ToggleServerActivation(EntityUid consoleUid, EntityUid serverUid)
    {
        if (!TryComp<MiningConsoleComponent>(consoleUid, out var consoleComp)
            || !consoleComp.LinkedServers.Contains(serverUid))
            return;

        if (!TryComp<MiningServerComponent>(serverUid, out var server) || server.IsBroken)
            return;

        server.IsActive = !server.IsActive;
        _ambient.SetAmbience(serverUid, server.IsActive);

        UpdateAppearance(serverUid, server);
        UpdateUi((consoleUid, consoleComp));
    }

    private void UpdateAppearance(EntityUid uid, MiningServerComponent? server = null)
    {
        if (!Resolve(uid, ref server))
            return;

        if (TryComp<AppearanceComponent>(uid, out var appearance))
        {
            _appearance.SetData(uid, MiningServerVisuals.MiningStage, server.MiningStage, appearance);
            _appearance.SetData(uid, MiningServerVisuals.IsActive, server.IsActive, appearance);
        }
    }

    private void OnDeviceListUpdate(EntityUid uid, MiningConsoleComponent comp, ref DeviceListUpdateEvent args)
    {
        comp.LinkedServers.Clear();

        foreach (var device in _deviceList.GetAllDevices(uid))
        {
            if (HasComp<MiningServerComponent>(device))
                comp.LinkedServers.Add(device);
        }

        UpdateUi((uid, comp));
    }

    private void OnToggleServerMode(Entity<MiningConsoleComponent> entity, ref MiningConsoleToggleServerModeMessage args)
    {
        var serverUid = GetEntity(args.ServerUid);

        if (!entity.Comp.LinkedServers.Contains(serverUid))
            return;

        if (!TryComp<MiningServerComponent>(serverUid, out var server))
            return;

        server.Mode = server.Mode == MiningMode.Credits
            ? MiningMode.Research
            : MiningMode.Credits;

        UpdateUi(entity);
    }

    private void OnSetGlobalActivation(Entity<MiningConsoleComponent> entity, ref MiningConsoleSetGlobalActivationMessage args)
    {
        SetGlobalActivation(entity, args.Active);
    }

    public void NotifyServerStateChanged(EntityUid serverUid)
    {
        var query = EntityQueryEnumerator<MiningConsoleComponent>();
        while (query.MoveNext(out var consoleUid, out var comp))
        {
            if (comp.LinkedServers.Contains(serverUid))
                UpdateUi((consoleUid, comp));
        }
    }

}
