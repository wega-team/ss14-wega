using System.Numerics;
using Content.Shared.Administration;
using Content.Shared.Body.Systems;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.Disease.Events;
using Content.Shared.Drunk;
using Content.Shared.Eye.Blinding.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Genetics;
using Content.Shared.Humanoid;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.StatusEffectNew;
using Content.Shared.Stealth;
using Content.Shared.Stealth.Components;
using Content.Shared.Stunnable;
using Content.Shared.Surgery;
using Content.Shared.Surgery.Components;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Shared.EntityEffects.Effects;

/// <summary>
/// Main Chiurizin metabolism effect. Handles cycle-based healing, stasis traps, position saving, and reagent purging.
/// </summary>
public sealed partial class Chiurizin : EntityEffectBase<Chiurizin>
{
    public override string? EntityEffectGuidebookText(IPrototypeManager prototype, IEntitySystemManager entSys) => null;
}

/// <inheritdoc cref="EntityEffectSystem{T,TEffect}"/>
public sealed partial class ChiurizinEffectSystem : EntityEffectSystem<MetaDataComponent, Chiurizin>
{
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private StatusEffectsSystem _statusNew = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedTransformSystem _xform = default!;
    [Dependency] private HumanoidProfileSystem _humanoid = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;
    [Dependency] private SharedDrunkSystem _drunk = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private AdminFrozenSystem _adminFrozen = default!;
    [Dependency] private StealthSystem _stealth = default!;
    [Dependency] private BloodstreamSystem _bloodstream = default!;
    [Dependency] private SharedSurgerySystem _surgery = default!;

    private static readonly EntProtoId EffectVisual = "ChiurizinStasisVisual";
    private static readonly ProtoId<ReagentPrototype> Reagent = "Chiurizin";

    private static readonly DamageSpecifier HealingDamage = new()
    {
        DamageDict = new Dictionary<ProtoId<DamageTypePrototype>, FixedPoint2>
        {
            ["Blunt"] = FixedPoint2.New(-5),
            ["Slash"] = FixedPoint2.New(-5),
            ["Heat"] = FixedPoint2.New(-5),
            ["Piercing"] = FixedPoint2.New(-5),
            ["Poison"] = FixedPoint2.New(-5),
            ["Radiation"] = FixedPoint2.New(-5),
            ["Asphyxiation"] = FixedPoint2.New(-5),
            ["Bloodloss"] = FixedPoint2.New(-5),
            ["Cellular"] = FixedPoint2.New(-5),
        }
    };

    protected override void Effect(Entity<MetaDataComponent> entity, ref EntityEffectEvent<Chiurizin> args)
    {
        var uid = entity.Owner;
        if (!HasComp<MobStateComponent>(uid) || _mobState.IsDead(uid))
            return;

        var state = EnsureComp<ChiurizinStateComponent>(uid);
        state.CycleCount++;

        if (_random.Prob(0.05f) && !HasComp<ChiurizinStasisComponent>(uid))
        {
            var duration = _random.NextFloat(5f, 20f);
            _adminFrozen.FreezeAndMute(uid);

            var stasis = EnsureComp<ChiurizinStasisComponent>(uid);
            stasis.Timer = duration;
            stasis.VisualEntity = SpawnAtPosition(EffectVisual, Transform(uid).Coordinates);

            if (HasComp<StealthComponent>(uid))
            {
                if (HasComp<InStealthComponent>(uid))
                    stasis.OriginalVisibility = _stealth.GetVisibility(uid);

                stasis.AddedStealth = false;
            }
            else
            {
                EnsureComp<StealthComponent>(uid);
                stasis.AddedStealth = true;
            }

            _stealth.RefreshStealth(uid);
            if (HasComp<InStealthComponent>(uid))
                _stealth.SetVisibility(uid, -1f);
        }

        if (_random.Prob(0.25f))
            state.SavedPosition = _xform.GetMapCoordinates(uid);

        if (_solution.TryGetSolution(uid, "bloodstream", out var purgeBsEntity, out var purgeBs))
        {
            var toRemove = new List<string>();
            foreach (var (reagent, _) in purgeBs.Contents)
            {
                if (reagent.Prototype == Reagent)
                    continue;

                toRemove.Add(reagent.Prototype);
                if (toRemove.Count >= 5)
                    break;
            }

            foreach (var id in toRemove)
                _solution.RemoveReagent(purgeBsEntity.Value, id, FixedPoint2.New(1));
        }

        if (state.CycleCount <= 20)
            ApplyCycles1To20(uid);
        else if (state.CycleCount <= 40)
            ApplyCycles20To40(uid, state);
        else
            ApplyCycles40Plus(uid, state);
    }

    private void ApplyCycles1To20(EntityUid uid)
    {
        _drunk.TryRemoveDrunkennessTime(uid, TimeSpan.FromSeconds(4));
        _damageable.TryChangeDamage(uid, HealingDamage, ignoreResistances: true);
        _statusNew.TryRemoveTime(uid, BlindnessSystem.BlindingStatusEffect, TimeSpan.FromSeconds(2));
        _statusNew.TryRemoveTime(uid, SharedStunSystem.StunId, TimeSpan.FromSeconds(5));
        _bloodstream.TryModifyBleedAmount((uid, null), -2f);
        _surgery.TryRemoveInternalDamage(uid, DamageCategory.InternalBleeding);
    }

    private void ApplyCycles20To40(EntityUid uid, ChiurizinStateComponent state)
    {
        if (_random.Prob(0.15f))
        {
            var ev = new CureDiseaseAttemptEvent(1f);
            RaiseLocalEvent(uid, ev, false);
        }

        if (_random.Prob(0.15f))
        {
            var ev = new CureDnaDiseaseAttemptEvent(0.15f);
            RaiseLocalEvent(uid, ev, false);
        }

        if (state.CycleCount == 30)
            _damageable.ClearAllDamage(uid);

        if (_random.Prob(0.25f) && TryComp<OperatedComponent>(uid, out var operated))
            _surgery.RegenerateMissingLimbs((uid, operated));
    }

    private void ApplyCycles40Plus(EntityUid uid, ChiurizinStateComponent state)
    {
        if (_random.Prob(0.5f) && state.TotalRejuvenations < 20)
        {
            if (TryComp<HumanoidProfileComponent>(uid, out var profile) && profile.Age > 18)
            {
                _humanoid.SetAge((uid, profile), profile.Age - 1);
                state.TotalRejuvenations++;
            }
        }

        if (_random.Prob(0.01f))
            state.CycleCount = 0;
    }
}
