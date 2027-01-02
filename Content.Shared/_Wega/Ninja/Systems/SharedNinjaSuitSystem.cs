using Content.Shared.Actions;
using Content.Shared.Charges.Systems;
using Content.Shared.Examine;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Movement.Pulling.Systems;
using Content.Shared.Ninja.Components;

namespace Content.Shared.Ninja.Systems;

public abstract partial class SharedNinjaSuitSystem
{
    [Dependency] private SharedChargesSystem _charges = default!;
    [Dependency] private ExamineSystemShared _examine = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private PullingSystem _pulling = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    [SubscribeLocalEvent]
    private void OnDash(Entity<NinjaSuitComponent> ent, ref DashEvent args)
    {
        var user = args.Performer;
        if (!_ninja.NinjaQuery.TryComp(user, out var ninja) || ninja.Katana is not { } katana)
            return;

        if (!_hands.IsHolding(user, katana, out _))
        {
            Popup.PopupEntity(Loc.GetString("dash-ability-not-held", ("item", katana)), user, user);
            return;
        }

        var origin = _transform.GetMapCoordinates(user);
        var target = _transform.ToMapCoordinates(args.Target);
        if (!_examine.InRangeUnOccluded(origin, target, SharedInteractionSystem.MaxRaycastRange, null))
        {
            Popup.PopupEntity(Loc.GetString("dash-ability-cant-see", ("item", katana)), user, user);
            return;
        }

        if (!_charges.TryUseCharge(katana))
        {
            Popup.PopupEntity(Loc.GetString("dash-ability-no-charges", ("item", katana)), user, user);
            return;
        }

        if (TryComp<PullableComponent>(user, out var pull) && _pulling.IsPulled(user, pull))
            _pulling.TryStopPull(user, pull);

        if (TryComp<PullerComponent>(user, out var puller) && TryComp<PullableComponent>(puller.Pulling, out var pullable))
            _pulling.TryStopPull(puller.Pulling.Value, pullable);

        var xform = Transform(user);
        _transform.SetCoordinates(user, xform, args.Target);
        _transform.AttachToGridOrMap(user, xform);

        var afterEv = new AfterDashEvent(user, origin, args.Target);
        RaiseLocalEvent(katana, ref afterEv);

        args.Handled = true;
    }

    /// <summary>
    /// Adds selectable ability actions via GetItemActionsEvent based on SpiderOS choices.
    /// Phase Cloak (row 1, Ghost) is handled by ToggleClothing + OnCloakCheck.
    /// </summary>
    private void AddChosenActionsViaEvent(GetItemActionsEvent args, NinjaSuitComponent comp, NinjaAbilityChoice[] choices)
    {
        // Row 0: Ghost=Smoke Screen, Snake=Chain Kunai, Steel=Shurikens
        switch (GetChoice(choices, 0))
        {
            case NinjaAbilityChoice.Ghost:
                args.AddAction(ref comp.SmokeScreenActionEntity, comp.SmokeScreenAction);
                break;

            case NinjaAbilityChoice.Snake:
                args.AddAction(ref comp.ChainKunaiActionEntity, comp.ChainKunaiAction);
                break;

            case NinjaAbilityChoice.Steel:
                args.AddAction(ref comp.ShurikenActionEntity, comp.ShurikenAction);
                break;
        }

        // Row 1: Ghost=Phase Cloak (ToggleClothing), Snake=Healing Cocktail, Steel=Adrenaline Burst
        switch (GetChoice(choices, 1))
        {
            case NinjaAbilityChoice.Snake:
                args.AddAction(ref comp.HealingCocktailActionEntity, comp.HealingCocktailAction);
                break;

            case NinjaAbilityChoice.Steel:
                args.AddAction(ref comp.AdrenalineBurstActionEntity, comp.AdrenalineBurstAction);
                break;
        }

        // Row 2: Ghost=Energy Clones, Snake=Emergency Teleport, Steel=EMP
        switch (GetChoice(choices, 2))
        {
            case NinjaAbilityChoice.Ghost:
                args.AddAction(ref comp.EnergyClonesActionEntity, comp.EnergyClonesAction);
                break;

            case NinjaAbilityChoice.Snake:
                args.AddAction(ref comp.EmergencyTeleportActionEntity, comp.EmergencyTeleportAction);
                break;

            case NinjaAbilityChoice.Steel:
                args.AddAction(ref comp.EmpActionEntity, comp.EmpAction);
                break;
        }

        // Row 3: Ghost=Chameleon Scanner, Snake=Caltrop, Steel=Energy Net
        switch (GetChoice(choices, 3))
        {
            case NinjaAbilityChoice.Ghost:
                args.AddAction(ref comp.ChameleonScannerActionEntity, comp.ChameleonScannerAction);
                break;

            case NinjaAbilityChoice.Snake:
                args.AddAction(ref comp.CaltropActionEntity, comp.CaltropAction);
                break;

            case NinjaAbilityChoice.Steel:
                args.AddAction(ref comp.EnergyNetActionEntity, comp.EnergyNetAction);
                break;
        }

        // Row 4: Ghost=Spirit Form
        if (GetChoice(choices, 4) == NinjaAbilityChoice.Ghost)
            args.AddAction(ref comp.SpiritFormActionEntity, comp.SpiritFormAction);
    }

    /// <summary>
    /// Returns the choice at <paramref name="index"/>, or null if that row is not configured.
    /// </summary>
    private static NinjaAbilityChoice? GetChoice(NinjaAbilityChoice[] choices, int index)
        => (uint)index < (uint)choices.Length ? choices[index] : null;
}
