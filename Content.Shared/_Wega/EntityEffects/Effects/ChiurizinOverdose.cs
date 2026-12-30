using Content.Shared.Administration.Systems;
using Content.Shared.Bed.Sleep;
using Content.Shared.Chemistry.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.Eye.Blinding.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Humanoid;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.StatusEffectNew;
using Content.Shared.Stunnable;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Shared.EntityEffects.Effects;

/// <summary>
/// Chiurizin overdose effect. Applied when the reagent quantity exceeds 30 units.
/// Handles aging, knockdown, teleportation, and extreme effects at age 100+.
/// </summary>
public sealed partial class ChiurizinOverdose : EntityEffectBase<ChiurizinOverdose>
{
    public override string? EntityEffectGuidebookText(IPrototypeManager prototype, IEntitySystemManager entSys) => null;
}

/// <inheritdoc cref="EntityEffectSystem{T,TEffect}"/>
public sealed partial class ChiurizinOverdoseEffectSystem : EntityEffectSystem<MetaDataComponent, ChiurizinOverdose>
{
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private StatusEffectsSystem _statusNew = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedTransformSystem _xform = default!;
    [Dependency] private HumanoidProfileSystem _humanoid = default!;
    [Dependency] private RejuvenateSystem _rejuvenate = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    private static readonly DamageSpecifier BrainDamage = new()
    {
        DamageDict = new Dictionary<ProtoId<DamageTypePrototype>, FixedPoint2>
        {
            ["Cellular"] = FixedPoint2.New(5),
        }
    };

    private static readonly DamageSpecifier SmallBluntDamage = new()
    {
        DamageDict = new Dictionary<ProtoId<DamageTypePrototype>, FixedPoint2>
        {
            ["Blunt"] = FixedPoint2.New(0.5f),
        }
    };

    private static readonly DamageSpecifier HypoxiaDamage = new()
    {
        DamageDict = new Dictionary<ProtoId<DamageTypePrototype>, FixedPoint2>
        {
            ["Asphyxiation"] = FixedPoint2.New(500),
        }
    };

    private static readonly string[] BackPainMessages =
    {
        "chiurizin-overdose-back-pain-1",
        "chiurizin-overdose-back-pain-2",
        "chiurizin-overdose-back-pain-3",
    };

    protected override void Effect(Entity<MetaDataComponent> entity, ref EntityEffectEvent<ChiurizinOverdose> args)
    {
        var uid = entity.Owner;
        if (!HasComp<MobStateComponent>(uid) || _mobState.IsDead(uid))
            return;

        TryComp<HumanoidProfileComponent>(uid, out var profile);
        var age = profile?.Age ?? 0;

        var agingChance = Math.Max(0.1f, (100f - age) / 100f);
        if (_random.Prob(agingChance) && profile != null)
            _humanoid.SetAge((uid, profile), profile.Age + _random.Next(1, 4));

        if (_random.Prob(0.5f))
        {
            _damageable.TryChangeDamage(uid, SmallBluntDamage, true);
            if (_random.Prob(0.25f))
            {
                var msg = Loc.GetString(_random.Pick(BackPainMessages));
                _popup.PopupEntity(msg, uid, uid, PopupType.SmallCaution);
            }
        }

        if (_random.Prob(0.2f))
            _stun.TryKnockdown(uid, TimeSpan.FromSeconds(3), false);

        if (_random.Prob(0.1f) && TryComp<ChiurizinStateComponent>(uid, out var state) && state.SavedPosition.HasValue)
            _xform.SetMapCoordinates(uid, state.SavedPosition.Value);

        if (_random.Prob(0.02f))
            _statusNew.TryAddStatusEffectDuration(uid, SleepingSystem.StatusEffectForcedSleeping, TimeSpan.FromSeconds(10));

        if (_random.Prob(0.01f))
        {
            _statusNew.TryAddStatusEffectDuration(uid, BlindnessSystem.BlindingStatusEffect, TimeSpan.FromSeconds(5));
            _damageable.TryChangeDamage(uid, BrainDamage, true);
        }

        if (age >= 100)
            ApplyExtremeAgeEffect(uid, profile);
    }

    private void ApplyExtremeAgeEffect(EntityUid uid, HumanoidProfileComponent? profile)
    {
        if (_random.Next(0, 2) == 0)
        {
            _damageable.TryChangeDamage(uid, HypoxiaDamage, ignoreResistances: true);
            return;
        }

        if (profile != null)
            _humanoid.SetAge((uid, profile), 90);

        if (TryComp<ChiurizinStateComponent>(uid, out var state))
            state.CycleCount = 0;

        _rejuvenate.PerformRejuvenate(uid);
    }
}
