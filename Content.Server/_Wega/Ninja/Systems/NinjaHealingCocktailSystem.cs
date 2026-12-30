using Content.Shared.Body.Components;
using Content.Server.Ninja.Components;
using Content.Shared.Chemistry;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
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
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private UseDelaySystem _useDelay = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;
    [Dependency] private ReactiveSystem _reactiveSystem = default!;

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

        var solution = new Solution();
        solution.AddReagent(ChiurizinReagent, FixedPoint2.New(ChiurizinDose));
        if (!TryInjectIntoSelf(user, solution))
            return;

        _popup.PopupEntity(Loc.GetString("ninja-healing-cocktail-activate"), user, user, PopupType.Medium);
    }

    #endregion

    #region Helpers

    /// <summary>
    /// Injects <paramref name="solution"/> into <paramref name="user"/>'s bloodstream the
    /// same way <see cref="InjectorSystem"/> does: trigger immediate injection-method
    /// reactions first, then add the (possibly reaction-modified) reagents to the
    /// bloodstream solution. Returns false if the user has no bloodstream or the
    /// injection cannot be resolved.
    /// </summary>
    private bool TryInjectIntoSelf(EntityUid user, Solution solution)
    {
        if (!TryComp<BloodstreamComponent>(user, out var bloodstream))
            return false;

        if (!_solution.ResolveSolution(user, bloodstream.BloodSolutionName,
                ref bloodstream.BloodSolution, out _))
            return false;

        _reactiveSystem.DoEntityReaction(user, solution, ReactionMethod.Injection);
        _solution.Inject(user, bloodstream.BloodSolution.Value, solution);

        return true;
    }

    #endregion
}
