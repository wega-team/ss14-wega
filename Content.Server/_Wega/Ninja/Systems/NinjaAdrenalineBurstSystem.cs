using Content.Server.Ninja.Components;
using Content.Server.Stack;
using Content.Shared.Body.Components;
using Content.Shared.Chemistry;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.FixedPoint;
using Content.Shared.Interaction;
using Content.Shared.Materials;
using Content.Shared.Ninja.Components;
using Content.Shared.Popups;
using Content.Shared.Stacks;
using Content.Shared.Timing.Components;
using Content.Shared.Timing.Systems;
using Robust.Shared.Prototypes;

namespace Content.Server.Ninja.Systems;

public sealed partial class NinjaAdrenalineBurstSystem : EntitySystem
{
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private UseDelaySystem _useDelay = default!;
    [Dependency] private StackSystem _stack = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;
    [Dependency] private ReactiveSystem _reactiveSystem = default!;

    private static readonly ProtoId<ReagentPrototype> HyperzineReagent = "Stimulants";
    private static readonly ProtoId<ReagentPrototype> UraniumReagent = "Uranium";
    private static readonly ProtoId<MaterialPrototype> UraniumMaterial = "Uranium";
    private const string SuitDisableDelayId = "suit_powers";

    #region Uranium loading

    [SubscribeLocalEvent]
    private void OnInteractUsing(Entity<NinjaSuitComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled)
            return;

        if (!TryComp<NinjaUraniumTankComponent>(ent, out var tank))
            return;

        var used = args.Used;
        if (!TryComp<PhysicalCompositionComponent>(used, out var physComp) ||
            !physComp.MaterialComposition.ContainsKey(UraniumMaterial))
            return;

        args.Handled = true;

        if (tank.UraniumStored >= tank.UraniumMax)
        {
            _popup.PopupEntity(Loc.GetString("ninja-uranium-full"), args.User, args.User);
            return;
        }

        var hasStack = TryComp<StackComponent>(used, out var stackComp);
        var count = hasStack ? stackComp!.Count : 1;
        var canAdd = Math.Min(count, tank.UraniumMax - tank.UraniumStored);

        tank.UraniumStored += canAdd;

        if (hasStack)
            _stack.SetCount((used, null), count - canAdd);
        else
            QueueDel(used);

        _popup.PopupEntity(
            Loc.GetString("ninja-uranium-inserted",
                ("amount", canAdd),
                ("total", tank.UraniumStored),
                ("max", tank.UraniumMax)),
            args.User,
            args.User);
    }

    #endregion

    #region Ability

    [SubscribeLocalEvent]
    private void OnAdrenalineBurst(Entity<NinjaSuitComponent> ent, ref NinjaAdrenalineBurstEvent args)
    {
        args.Handled = true;

        var suit = ent.Owner;
        var user = args.Performer;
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
        solution.AddReagent(HyperzineReagent, FixedPoint2.New(10f));
        solution.AddReagent(UraniumReagent, FixedPoint2.New(5f));

        if (!TryInjectIntoSelf(user, solution))
            return;

        _popup.PopupEntity(Loc.GetString("ninja-adrenaline-activate"), user, user);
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
