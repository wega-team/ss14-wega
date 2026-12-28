using Content.Server.Power.Components;
using Content.Shared.Mining.Components;
using Content.Server.Atmos.EntitySystems;
using Content.Shared.Audio;
using Content.Shared.Examine;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Components;
using Robust.Shared.Prototypes;
using Content.Server.Electrocution;
using Content.Shared.Popups;
using Content.Server.Stack;
using Content.Shared.Stacks;
using Content.Shared.Interaction;
using Content.Shared.DoAfter;
using Content.Shared.Mining;

namespace Content.Server.Mining;

public sealed partial class MiningServerSystem : EntitySystem
{
    [Dependency] private SharedAmbientSoundSystem _ambient = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private AtmosphereSystem _atmosphereSystem = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private SharedTransformSystem _xform = default!;
    [Dependency] private ElectrocutionSystem _electrocution = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private StackSystem _stack = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private MiningConsoleSystem _consoles = default!;

    private static readonly ProtoId<DamageTypePrototype> StructuralDamage = "Structural";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MiningServerComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<MiningServerComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<MiningServerComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<MiningServerComponent, MiningServerRepairDoAfterEvent>(OnRepairDoAfter);
    }

    public override void Update(float frameTime)
    {
        var query = EntityQueryEnumerator<MiningServerComponent, PowerConsumerComponent>();

        while (query.MoveNext(out var uid, out var server, out var consumer))
        {
            // Thermal exchange — server temp drifts toward surrounding tiles,
            // not its own exhaust tile.
            if (GetSurroundingTemperature(uid) is { } ambient)
            {
                server.CurrentTemperature += (ambient - server.CurrentTemperature)
                    * server.ThermalExchangeRate * frameTime;
            }

            var chargeDemand = server.BatteryCharge < server.BatteryCapacity
                ? server.BatteryRechargeRate
                : 0f;

            var targetDraw = server.IsBroken
                ? 0f
                : (server.IsActive ? server.ActualPowerConsumption : 0f) + chargeDemand;

            if (consumer.DrawRate != targetDraw)
                consumer.DrawRate = targetDraw;

            var serverDraw = server.IsActive ? server.ActualPowerConsumption : 0f;
            var surplus = consumer.ReceivedPower - serverDraw;

            if (surplus > 0)
            {
                // grid covers the server — leftover goes into the battery
                var charge = Math.Min(surplus, server.BatteryRechargeRate);
                server.BatteryCharge = Math.Min(server.BatteryCapacity,
                    server.BatteryCharge + charge * frameTime);
            }
            else if (server.IsActive)
            {
                // grid under-supplies — battery covers the shortfall
                server.BatteryCharge = Math.Max(0f,
                    server.BatteryCharge + surplus * frameTime); // surplus is negative
            }

            var powered = surplus >= 0 || server.BatteryCharge > 0;

            if (server.IsActive && !powered)
            {
                server.IsActive = false;
                _ambient.SetAmbience(uid, false);
                UpdateAppearance(uid, server);
                _consoles.NotifyServerStateChanged(uid);
            }

            // Self-heat and mining output — only when powered and not broken.
            if (powered && !server.IsBroken)
            {
                if (server.IsActive)
                {
                    var heatGeneration = server.ActualHeatGeneration * frameTime;
                    server.CurrentTemperature += heatGeneration;
                    HeatSurroundingAtmosphere(uid, server, heatGeneration);

                    var efficiency = GetEfficiency(server);
                    if (server.Mode == MiningMode.Credits)
                        server.StoredCredits += efficiency * frameTime;
                    else
                        server.StoredResearch += efficiency * frameTime;
                }
            }

            if (server.IsActive)
                ApplyTemperatureDamage(uid, server, frameTime);

            UpdateBrokenState(uid, server);
        }
    }

    /// <summary>
    /// Applies structural damage when the server's own temperature leaves the
    /// safe band — the further outside, the faster it takes damage.
    /// </summary>
    private void ApplyTemperatureDamage(EntityUid uid, MiningServerComponent server, float frameTime)
    {
        float damagePerSecond;
        if (server.CurrentTemperature < server.MinSafeTemperature)
            damagePerSecond = (server.MinSafeTemperature - server.CurrentTemperature) * server.ColdDamageFactor;
        else if (server.CurrentTemperature > server.MaxSafeTemperature)
            damagePerSecond = (server.CurrentTemperature - server.MaxSafeTemperature) * server.HeatDamageFactor;
        else
            return;

        var damage = new DamageSpecifier(_proto.Index(StructuralDamage), damagePerSecond * frameTime);
        _damageable.TryChangeDamage(uid, damage, ignoreResistances: true);
    }

    /// <summary>
    /// Latches <see cref="MiningServerComponent.IsBroken"/> once accumulated damage
    /// crosses the threshold; clears it if the machine is repaired below it.
    /// </summary>
    private void UpdateBrokenState(EntityUid uid, MiningServerComponent server)
    {
        if (!TryComp<DamageableComponent>(uid, out var dmgComp))
            return;

        var overThreshold = _damageable.TryGetDamageGreaterThan(
            (uid, dmgComp), server.BrokenDamageThreshold, out _);

        if (overThreshold == server.IsBroken)
            return;

        server.IsBroken = overThreshold;

        if (overThreshold)
        {
            server.IsActive = false;
            _ambient.SetAmbience(uid, false);
            _consoles.NotifyServerStateChanged(uid);
        }
        UpdateAppearance(uid, server);
    }

    private void OnMapInit(Entity<MiningServerComponent> ent, ref MapInitEvent args)
        => ent.Comp.MiningStage = 1;

    private void OnExamined(EntityUid uid, MiningServerComponent server, ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        args.PushMarkup(Loc.GetString("mining-server-examined-id",
            ("id", uid.Id)));

        var chargePercent = server.BatteryCapacity > 0
            ? server.BatteryCharge / server.BatteryCapacity * 100f
            : 0f;

        args.PushMarkup(Loc.GetString("mining-server-examined-charge",
            ("percent", chargePercent.ToString("F0"))));
    }

    private void OnInteractUsing(EntityUid uid, MiningServerComponent server, InteractUsingEvent args)
    {
        if (args.Handled)
            return;

        // must be LV cable stack
        if (!TryComp<StackComponent>(args.Used, out var stack) ||
            stack.StackTypeId != "Cable")
            return;

        // nothing to repair
        if (!TryComp<DamageableComponent>(uid, out var dmgComp)
            || !_damageable.TryGetDamageGreaterThan((uid, dmgComp), 0f, out _))
            return;

        // live server: shock check — insulated gloves block the shock and allow hot-repair
        if (server.IsActive
            && _electrocution.TryDoElectrocution(args.User, uid, 10, TimeSpan.FromSeconds(1), true))
        {
            args.Handled = true;
            _popup.PopupEntity(Loc.GetString("mining-server-repair-shocked"), uid, args.User);
            return;
        }

        var doAfterArgs = new DoAfterArgs(EntityManager,
            args.User,
            TimeSpan.FromSeconds(3),
            new MiningServerRepairDoAfterEvent(),
            uid,
            target: uid,
            used: args.Used)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true,
        };

        args.Handled = _doAfter.TryStartDoAfter(doAfterArgs);
    }

    private void OnRepairDoAfter(EntityUid uid, MiningServerComponent server, ref MiningServerRepairDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled)
            return;

        if (args.Used is not { } used || !TryComp<StackComponent>(used, out var stack))
            return;

        // re-check: still damaged, and if the server is still live the shock check applies again
        if (!TryComp<DamageableComponent>(uid, out var dmgComp)
            || !_damageable.TryGetDamageGreaterThan((uid, dmgComp), 0f, out _))
            return;

        if (server.IsActive
            && _electrocution.TryDoElectrocution(args.User, uid, 10, TimeSpan.FromSeconds(1), true))
        {
            _popup.PopupEntity(Loc.GetString("mining-server-repair-shocked"), uid, args.User);
            args.Handled = true;
            return;
        }

        args.Handled = true;
        _stack.SetCount((used, stack), stack.Count - 1);
        var heal = new DamageSpecifier(_proto.Index(StructuralDamage), -50);
        _damageable.TryChangeDamage(uid, heal, ignoreResistances: true);
        _popup.PopupEntity(Loc.GetString("mining-server-repaired"), uid, args.User);
    }

    private float GetEfficiency(MiningServerComponent server)
    {
        return server.Mode switch
        {
            MiningMode.Credits => server.MiningStage * server.CreditsPerStage,
            MiningMode.Research => server.MiningStage * server.ResearchPerStage,
            _ => 0f
        };
    }

    private void HeatSurroundingAtmosphere(EntityUid uid, MiningServerComponent server, float heatEnergy)
    {
        if (_atmosphereSystem.GetContainingMixture(uid, excite: true) is { } atmosphere)
            _atmosphereSystem.AddHeat(atmosphere, heatEnergy * server.AmbientHeatTransfer);
    }

    /// <summary>
    /// Average temperature of own tile plus the 4 adjacent tiles. Returns null if none have gas.
    /// </summary>
    private float? GetSurroundingTemperature(EntityUid uid)
    {
        var xform = Transform(uid);
        var center = _xform.GetGridTilePositionOrDefault((uid, xform));

        float sum = 0f;
        var count = 0;

        // the server's own tile
        var centerMix = _atmosphereSystem.GetContainingMixture(uid);
        if (centerMix != null && centerMix.TotalMoles > 0f)
        {
            sum += centerMix.Temperature;
            count++;
        }

        // 4 adjacent tiles
        foreach (var offset in new[]
        {
            new Vector2i(1, 0), new Vector2i(-1, 0),
            new Vector2i(0, 1), new Vector2i(0, -1)
        })
        {
            var mixture = _atmosphereSystem.GetTileMixture(
                xform.GridUid, xform.MapUid, center + offset);

            if (mixture == null || mixture.TotalMoles <= 0f)
                continue;

            sum += mixture.Temperature;
            count++;
        }

        return count > 0 ? sum / count : null;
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
}
