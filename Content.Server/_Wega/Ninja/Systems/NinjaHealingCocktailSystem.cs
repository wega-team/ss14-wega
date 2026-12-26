using Content.Shared.Body.Systems;
using Content.Server.Ninja.Components;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.FixedPoint;
using Content.Shared.Ninja.Components;
using Content.Shared.Popups;
using Content.Shared.Timing.Components;
using Content.Shared.Timing.Systems;
using Robust.Shared.Prototypes;

namespace Content.Server.Ninja.Systems;

public sealed partial class NinjaHealingCocktailSystem : EntitySystem
{
    [Dependency] private NinjaCloakSystem _cloak = default!;
    [Dependency] private BloodstreamSystem _blood = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private UseDelaySystem _useDelay = default!;

    private static readonly ProtoId<ReagentPrototype> ChiurizinReagent = "Chiurizin";

    private const float ChiurizinDose = 20f;
    private const string SuitDisableDelayId = "suit_powers";

    #region Ability

    [SubscribeLocalEvent]
    private void OnHealingCocktail(Entity<NinjaSuitComponent> ent, ref NinjaHealingCocktailEvent args)
    {
        var suit = ent.Owner;
        var user = args.Performer;
        if (_cloak.TryRevealCloak(user))
            return;

        args.Handled = true;

        if (!TryComp<NinjaUraniumTankComponent>(suit, out var tank))
            return;

        if (TryComp<UseDelayComponent>(suit, out var delay) &&
            _useDelay.IsDelayed((suit, delay), SuitDisableDelayId))
            return;

        if (tank.UraniumStored < tank.UraniumBurstCost)
        {
            _popup.PopupEntity(Loc.GetString("ninja-adrenaline-no-uranium"), user, user);
            return;
        }

        tank.UraniumStored -= tank.UraniumBurstCost;
        Dirty(suit, tank);

        InjectCocktail(user);
        _popup.PopupEntity(Loc.GetString("ninja-healing-cocktail-activate"), user, user, PopupType.Medium);
    }

    /// <summary>
    /// Builds the healing cocktail solution and injects it into <paramref name="user"/>'s bloodstream.
    /// </summary>
    private void InjectCocktail(EntityUid user)
    {
        var inject = new Solution();
        inject.AddReagent(ChiurizinReagent, FixedPoint2.New(ChiurizinDose));
        _blood.TryAddToBloodstream(user, inject);
    }

    #endregion
}
