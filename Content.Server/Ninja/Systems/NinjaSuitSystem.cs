using Content.Server.Ninja.Events;
using Content.Shared.Actions;
using Content.Shared.Charges.Systems;
using Content.Shared.Clothing.Components;
using Content.Shared.Emp;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Ninja;
using Content.Shared.Ninja.Components;
using Content.Shared.Ninja.Systems;
using Content.Shared.Power.Components;
using Content.Shared.PowerCell;
using Content.Shared.PowerCell.Components;
using Robust.Shared.Containers;
using Robust.Shared.Utility;

namespace Content.Server.Ninja.Systems;

/// <summary>
/// Handles power cell upgrading and actions.
/// TODO: Move all of this to shared and predict it
/// </summary>
public sealed partial class NinjaSuitSystem : SharedNinjaSuitSystem
{
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedEmpSystem _emp = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private NinjaCloakSystem _cloak = default!;
    [Dependency] private SpaceNinjaSystem _ninja = default!;
    [Dependency] private PowerCellSystem _powerCell = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private NinjaWidowArtSystem _widowArt = default!;
    [Dependency] private NinjaCloningSystem _ninjaCloning = default!;
    [Dependency] private SharedChargesSystem _charges = default!;

    // How much the cell score should be increased per 1 AutoRechargeRate.
    private const int AutoRechargeValue = 100;

    // Dash action icon showing the bound katana's remaining charges (arrows_0..3).
    private static readonly ResPath DashIconRsi = new("_Wega/Actions/ninja.rsi");
    private const int MaxDashCharges = 3;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        // Keep the suit's dash action icon (arrows_N) in sync with the bound katana's charges.
        var query = EntityQueryEnumerator<SpaceNinjaComponent>();
        while (query.MoveNext(out _, out var ninja))
        {
            if (ninja.Katana is not { } katana || ninja.Suit is not { } suit)
                continue;

            if (!TryComp<NinjaSuitComponent>(suit, out var suitComp) || suitComp.DashActionEntity is not { } action)
                continue;

            var charges = Math.Clamp(_charges.GetCurrentCharges(katana), 0, MaxDashCharges);
            if (charges == suitComp.LastShownDashCharges)
                continue;

            suitComp.LastShownDashCharges = charges;
            _actions.SetIcon(action, new SpriteSpecifier.Rsi(DashIconRsi, $"arrows_{charges}"));
        }
    }

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<NinjaSuitComponent, ContainerIsInsertingAttemptEvent>(OnSuitInsertAttempt);
        SubscribeLocalEvent<NinjaSuitComponent, RecallKatanaEvent>(OnRecallKatana);
        SubscribeLocalEvent<NinjaSuitComponent, NinjaEmpEvent>(OnEmp);
    }

    protected override void NinjaEquipped(Entity<NinjaSuitComponent> ent, Entity<SpaceNinjaComponent> user)
    {
        base.NinjaEquipped(ent, user);

        // raise event to let ninja components get starting battery
        _ninja.GetNinjaBattery(user.Owner, out var uid, out var _);

        if (uid is not { } battery_uid)
            return;

        var ev = new NinjaBatteryChangedEvent(battery_uid, ent.Owner);
        RaiseLocalEvent(ent, ref ev);
        RaiseLocalEvent(user, ref ev);
    }

    private void OnSuitInsertAttempt(EntityUid uid, NinjaSuitComponent comp, ContainerIsInsertingAttemptEvent args)
    {
        // this is for handling battery upgrading, not stopping actions from being added
        // if another container like ActionsContainer is specified, don't handle it
        if (TryComp<PowerCellSlotComponent>(uid, out var slot) && args.Container.ID != slot.CellSlotId)
            return;

        // no power cell for some reason??? allow it
        if (!_powerCell.TryGetBatteryFromSlot(uid, out var battery))
            return;

        if (!TryComp<BatteryComponent>(args.EntityUid, out var inserting))
        {
            args.Cancel();
            return;
        }

        var user = Transform(uid).ParentUid;

        // can only upgrade power cell, not swap to recharge instantly otherwise ninja could just swap batteries with flashlights in maints for easy power
        if (GetCellScore(args.EntityUid, inserting) <= GetCellScore(battery.Value, battery.Value))
        {
            args.Cancel();
            Popup.PopupEntity(Loc.GetString("ninja-cell-downgrade"), user, user);
            return;
        }

        // tell ninja abilities that use battery to update it so they don't use charge from the old one
        if (!_ninja.IsNinja(user))
            return;

        var ev = new NinjaBatteryChangedEvent(args.EntityUid, uid);
        RaiseLocalEvent(uid, ref ev);
        RaiseLocalEvent(user, ref ev);
    }

    // this function assigns a score to a power cell depending on the capacity, to be used when comparing which cell is better.
    private float GetCellScore(EntityUid uid, BatteryComponent battcomp)
    {
        // if a cell is able to automatically recharge, boost the score drastically depending on the recharge rate,
        // this is to ensure a ninja can still upgrade to a micro reactor cell even if they already have a medium or high.
        if (TryComp<BatterySelfRechargerComponent>(uid, out var selfcomp))
            return battcomp.MaxCharge + selfcomp.AutoRechargeRate * AutoRechargeValue;
        return battcomp.MaxCharge;
    }

    protected override void UserUnequippedSuit(Entity<NinjaSuitComponent> ent, Entity<SpaceNinjaComponent> user)
    {
        base.UserUnequippedSuit(ent, user);

    }

    private void OnRecallKatana(Entity<NinjaSuitComponent> ent, ref RecallKatanaEvent args)
    {
        var (uid, comp) = ent;
        var user = args.Performer;

        if (_cloak.TryRevealCloak(user))
            return;

        if (!_ninja.NinjaQuery.TryComp(user, out var ninja) || ninja.Katana == null)
            return;

        args.Handled = true;

        var katana = ninja.Katana.Value;
        var coords = _transform.GetWorldPosition(katana);
        var distance = (_transform.GetWorldPosition(user) - coords).Length();
        var chargeNeeded = distance * comp.RecallCharge;
        if (!_ninja.TryUseCharge(user, chargeNeeded))
        {
            Popup.PopupEntity(Loc.GetString("ninja-no-power"), user, user);
            return;
        }

        if (CheckDisabled(ent, user))
            return;

        // TODO: teleporting into belt slot
        var message = _hands.TryPickupAnyHand(user, katana)
            ? "ninja-katana-recalled"
            : "ninja-hands-full";
        Popup.PopupEntity(Loc.GetString(message), user, user);
    }

    private void OnEmp(Entity<NinjaSuitComponent> ent, ref NinjaEmpEvent args)
    {
        var (uid, comp) = ent;
        var user = args.Performer;

        if (_cloak.TryRevealCloak(user))
            return;

        args.Handled = true;
        if (!_ninja.TryUseCharge(user, comp.EmpCharge))
        {
            Popup.PopupEntity(Loc.GetString("ninja-no-power"), user, user);
            return;
        }

        if (CheckDisabled(ent, user))
            return;

        _emp.EmpPulse(Transform(user).Coordinates, comp.EmpRange, comp.EmpConsumption, comp.EmpDuration, user);
    }

    /// <summary>
    /// Grant the abilities chosen via SpiderOS to the ninja.
    /// Called from <c>SpiderOSSystem</c> when activation completes.
    /// </summary>
    public void GrantChosenAbilities(EntityUid suitUid, EntityUid user, NinjaAbilityChoice[] choices)
    {
        if (!TryComp<NinjaSuitComponent>(suitUid, out var comp))
            return;

        // Row 0: Ghost=Smoke Screen, Snake=Chain Kunai, Steel=Shurikens
        switch (GetChoice(choices, 0))
        {
            case NinjaAbilityChoice.Ghost:
                _actions.AddAction(user, ref comp.SmokeScreenActionEntity, comp.SmokeScreenAction, suitUid);
                break;
            case NinjaAbilityChoice.Snake:
                _actions.AddAction(user, ref comp.ChainKunaiActionEntity, comp.ChainKunaiAction, suitUid);
                break;
            case NinjaAbilityChoice.Steel:
                _actions.AddAction(user, ref comp.ShurikenActionEntity, comp.ShurikenAction, suitUid);
                break;
        }

        // Row 1: Ghost=Phase Cloak, Snake=Healing Cocktail, Steel=Adrenaline Burst
        switch (GetChoice(choices, 1))
        {
            case NinjaAbilityChoice.Ghost:
                // Phase Cloak action lives on ToggleClothingComponent; grant the pre-existing action entity.
                if (TryComp<ToggleClothingComponent>(suitUid, out var toggle) && toggle.ActionEntity.HasValue)
                    _actions.AddActionDirect(user, toggle.ActionEntity.Value);
                break;
            case NinjaAbilityChoice.Snake:
                _actions.AddAction(user, ref comp.HealingCocktailActionEntity, comp.HealingCocktailAction, suitUid);
                break;
            case NinjaAbilityChoice.Steel:
                _actions.AddAction(user, ref comp.AdrenalineBurstActionEntity, comp.AdrenalineBurstAction, suitUid);
                break;
        }

        // Row 2: Ghost=Energy Clones, Snake=Emergency Teleport, Steel=EMP
        switch (GetChoice(choices, 2))
        {
            case NinjaAbilityChoice.Ghost:
                _actions.AddAction(user, ref comp.EnergyClonesActionEntity, comp.EnergyClonesAction, suitUid);
                break;
            case NinjaAbilityChoice.Snake:
                _actions.AddAction(user, ref comp.EmergencyTeleportActionEntity, comp.EmergencyTeleportAction, suitUid);
                break;
            case NinjaAbilityChoice.Steel:
                _actions.AddAction(user, ref comp.EmpActionEntity, comp.EmpAction, suitUid);
                break;
        }

        // Row 3: Ghost=Chameleon Scanner, Snake=Caltrop, Steel=Energy Net
        switch (GetChoice(choices, 3))
        {
            case NinjaAbilityChoice.Ghost:
            {
                var chameleon = EnsureComp<NinjaChameleonComponent>(suitUid);
                // Suit is already equipped at this point, so ClothingGotEquippedEvent won't fire — set wearer manually.
                chameleon.WearerEntity = user;
                _actions.AddAction(user, ref comp.ChameleonScannerActionEntity, comp.ChameleonScannerAction, suitUid);
                break;
            }
            case NinjaAbilityChoice.Snake:
                _actions.AddAction(user, ref comp.CaltropActionEntity, comp.CaltropAction, suitUid);
                break;
            case NinjaAbilityChoice.Steel:
                _actions.AddAction(user, ref comp.EnergyNetActionEntity, comp.EnergyNetAction, suitUid);
                break;
        }

        // Row 4: Ghost=Spirit Form, Snake=Cloning, Steel=Widow's Martial Art
        switch (GetChoice(choices, 4))
        {
            case NinjaAbilityChoice.Ghost:
                _actions.AddAction(user, ref comp.SpiritFormActionEntity, comp.SpiritFormAction, suitUid);
                break;
            case NinjaAbilityChoice.Snake:
            {
                if (HasComp<NinjaCloningComponent>(user))
                    break;

                var cloningComp = AddComp<NinjaCloningComponent>(user);
                cloningComp.SavedChoices = (NinjaAbilityChoice[]) choices.Clone();
                if (TryComp<SpiderOSComponent>(suitUid, out var spiderOS))
                {
                    cloningComp.SavedSuitColor = spiderOS.SuitColor;
                    cloningComp.SavedSuitGender = spiderOS.SuitGender;
                    cloningComp.SavedSuitStyleVariant = spiderOS.SuitStyleVariant;
                }
                // Bind the capsule on the same map so cloning respawns at the right planet.
                _ninjaCloning.BindCapsule(user, cloningComp);
                Dirty(user, cloningComp);
                break;
            }
            case NinjaAbilityChoice.Steel:
                _widowArt.GrantWidowArt(suitUid, user);
                break;
        }

        Dirty(suitUid, comp);
    }

    /// <summary>
    /// Returns the choice at <paramref name="index"/>, or null if that row is not configured.
    /// </summary>
    private static NinjaAbilityChoice? GetChoice(NinjaAbilityChoice[] choices, int index)
        => (uint)index < (uint)choices.Length ? choices[index] : null;
}
