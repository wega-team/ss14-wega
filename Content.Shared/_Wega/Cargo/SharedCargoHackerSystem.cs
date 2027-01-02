using Content.Shared.Cargo.Components;
using Content.Shared.DoAfter;
using Content.Shared.Interaction;
using Content.Shared.Item;
using Content.Shared.Ninja.Systems;

namespace Content.Shared.Cargo;

public abstract partial class SharedCargoHackerSystem : EntitySystem
{
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedNinjaGlovesSystem _gloves = default!;

    [SubscribeLocalEvent]
    private void OnBeforeInteractHand(Entity<CargoHackerComponent> ent, ref BeforeInteractHandEvent args)
    {
        if (args.Handled || !_gloves.AbilityCheck(ent, args, out var target))
            return;

        if (HasComp<ItemComponent>(target) || !HasComp<CargoOrderConsoleComponent>(target))
            return;

        var doAfterArgs = new DoAfterArgs(EntityManager, ent, ent.Comp.Delay,
            new CargoHackDoAfterEvent(), target: target, used: ent, eventTarget: ent)
        {
            BreakOnDamage = true,
            BreakOnMove = true,
            MovementThreshold = 0.5f,
        };

        _doAfter.TryStartDoAfter(doAfterArgs);
        args.Handled = true;
    }
}
