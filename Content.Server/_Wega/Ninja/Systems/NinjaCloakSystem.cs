using Content.Server.Ninja.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Examine;
using Content.Shared.Inventory;
using Content.Shared.Item.ItemToggle;
using Content.Shared.Movement.Components;
using Content.Shared.Ninja.Components;
using Robust.Server.Audio;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using System.Numerics;
using Content.Shared.Damage.Prototypes;
using JetBrains.Annotations;

namespace Content.Server.Ninja.Systems;

/// <summary>
/// Handles ninja phase cloak: full invisibility, examine blocking, overheating, and spark effects.
/// </summary>
public sealed partial class NinjaCloakSystem : EntitySystem
{
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private AudioSystem _audio = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private ItemToggleSystem _toggle = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private static readonly EntProtoId NinjaCloakEffectProto = "NinjaCloakEffect";
    private static readonly EntProtoId NinjaUncloakEffectProto = "NinjaUncloakEffect";
    private static readonly EntProtoId SparksEffectProto = "EffectSparks";
    private const string OuterClothingSlot = "outerClothing";

    private static readonly SoundSpecifier SparksSound =
        new SoundCollectionSpecifier("sparks", AudioParams.Default.WithVolume(-4f));

    private static readonly List<ProtoId<DamageTypePrototype>> SkipDamages = new()
    {
        "Asphyxiation", "Bloodloss",
    };

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<NinjaCloakHeatComponent>();
        while (query.MoveNext(out var suitUid, out var heat))
        {
            if (heat.IsCloaked)
            {
                heat.Heat = MathF.Min(
                    heat.Heat + NinjaCloakHeatComponent.HeatRate * frameTime,
                    NinjaCloakHeatComponent.MaxHeat);
            }
            else
            {
                heat.Heat = MathF.Max(
                    heat.Heat - NinjaCloakHeatComponent.CoolRate * frameTime,
                    0f);
            }

            if (heat.Heat <= NinjaCloakHeatComponent.SparkThreshold)
            {
                heat.SparkTimer = 0f;
                continue;
            }

            heat.SparkTimer += frameTime;
            if (heat.SparkTimer < NinjaCloakHeatComponent.SparkCheckInterval)
                continue;

            heat.SparkTimer = 0f;
            if (!_random.Prob(heat.SparkChance))
                continue;

            var wearer = Transform(suitUid).ParentUid;
            if (wearer.IsValid() && !TerminatingOrDeleted(wearer))
                SpawnSparks(wearer);
        }
    }

    [SubscribeLocalEvent]
    private void OnCloakInit(Entity<NinjaCloakActiveComponent> ent, ref ComponentInit args)
    {
        if (TryGetHeat(ent.Owner, out var heat))
            heat.IsCloaked = true;

        EnsureComp<FootstepModifierComponent>(ent.Owner);
        SpawnCloakEffect(ent.Owner, NinjaCloakEffectProto);
    }

    [SubscribeLocalEvent]
    private void OnCloakShutdown(Entity<NinjaCloakActiveComponent> ent, ref ComponentShutdown args)
    {
        if (TryGetHeat(ent.Owner, out var heat))
            heat.IsCloaked = false;

        RemComp<FootstepModifierComponent>(ent.Owner);
        SpawnCloakEffect(ent.Owner, NinjaUncloakEffectProto);
    }

    #region Examine

    [SubscribeLocalEvent]
    private void OnExamineAttempt(Entity<NinjaCloakActiveComponent> ent, ref ExamineAttemptEvent args)
    {
        var source = args.Examiner;
        do
        {
            if (source == ent.Owner)
                return;

            source = Transform(source).ParentUid;
        } while (source.IsValid());

        args.Cancel();
    }

    [SubscribeLocalEvent]
    private void OnExamined(Entity<NinjaCloakActiveComponent> ent, ref ExaminedEvent args)
    {
        args.PushMarkup(Loc.GetString("stealth-visual-effect", ("target", ent.Owner)));
    }

    [SubscribeLocalEvent]
    private void OnHeatExamined(Entity<NinjaCloakHeatComponent> ent, ref ExaminedEvent args)
    {
        var pct = (int)MathF.Round(ent.Comp.Heat);
        var (color, labelKey) = ent.Comp.Heat switch
        {
            <= NinjaCloakHeatComponent.SparkThreshold => ("green",  "ninja-cloak-thermostat-nominal"),
            < 75f => ("yellow", "ninja-cloak-thermostat-light"),
            < 90f => ("orange", "ninja-cloak-thermostat-moderate"),
            _ => ("red",    "ninja-cloak-thermostat-critical")
        };

        var label = Loc.GetString(labelKey);
        args.PushMarkup(Loc.GetString("ninja-cloak-thermostat-examine",
            ("color", color),
            ("label", label),
            ("pct", pct)));
    }

    #endregion

    #region Damage reveal

    [SubscribeLocalEvent]
    private void OnCloakedDamaged(Entity<NinjaCloakActiveComponent> ent, ref DamageDealtEvent args)
    {
        if (!args.AnyPositive)
            return;

        var onlySkip = true;
        foreach (var (type, amount) in args.Damage.DamageDict)
        {
            if (amount <= 0f)
                continue;

            if (!SkipDamages.Contains(type))
            {
                onlySkip = false;
                break;
            }
        }

        if (onlySkip)
            return;

        if (!_inventory.TryGetSlotEntity(ent.Owner, OuterClothingSlot, out var suitUid))
            return;

        _toggle.TryDeactivate(suitUid.Value, ent.Owner);
    }

    #endregion

    #region Heat

    private void SpawnSparks(EntityUid uid)
    {
        var pos = Transform(uid).Coordinates;
        var count = _random.Next(2, 5);
        for (var i = 0; i < count; i++)
        {
            var offset = new Vector2(
                _random.NextFloat(-0.4f, 0.4f),
                _random.NextFloat(-0.4f, 0.4f));

            SpawnAtPosition(SparksEffectProto, pos.Offset(offset));
        }
        _audio.PlayPvs(SparksSound, uid);
    }

    #endregion

    #region Cloak effects

    /// <summary>
    /// Spawns a cloak/uncloak effect on the ninja, oriented to the way they are facing.
    /// </summary>
    private void SpawnCloakEffect(EntityUid uid, EntProtoId proto)
    {
        if (TerminatingOrDeleted(uid))
            return;

        var fx = SpawnAtPosition(proto, Transform(uid).Coordinates);
        // The mob's transform world rotation is its facing (set by the mover), same basis the phase
        // effect uses. Snap to a cardinal so the directional sprite shows the right frame.
        var facing = _transform.GetWorldRotation(uid).GetCardinalDir().ToAngle();
        _transform.SetWorldRotation(fx, facing);
    }

    #endregion

    #region Public API

    /// <summary>
    /// If the ninja is cloaked, deactivates the cloak and returns true.
    /// </summary>
    [PublicAPI]
    public bool TryRevealCloak(EntityUid performer)
    {
        if (!HasComp<NinjaCloakActiveComponent>(performer))
            return false;

        if (!_inventory.TryGetSlotEntity(performer, OuterClothingSlot, out var suitUid))
            return false;

        _toggle.TryDeactivate(suitUid.Value, performer);
        return true;
    }

    #endregion

    #region Helpers

    private bool TryGetHeat(EntityUid wearerUid, out NinjaCloakHeatComponent heat)
    {
        heat = default!;
        return _inventory.TryGetSlotEntity(wearerUid, OuterClothingSlot, out var suit)
               && TryComp(suit, out heat!);
    }

    #endregion
}
