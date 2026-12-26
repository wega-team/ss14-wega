using Content.Shared.Actions;
using Content.Shared.Clothing;
using Content.Shared.Clothing.Components;
using Content.Shared.Inventory.Events;
using Content.Shared.Item.ItemToggle;
using Content.Shared.Item.ItemToggle.Components;
using Content.Shared.Ninja.Components;
using Content.Shared.Popups;
using Content.Shared.Timing.Components;
using Content.Shared.Timing.Systems;
using Robust.Shared.Audio.Systems;

namespace Content.Shared.Ninja.Systems;

/// <summary>
/// Handles (un)equipping and provides some API functions.
/// </summary>
public abstract partial class SharedNinjaSuitSystem : EntitySystem
{
    [Dependency] private ActionContainerSystem _actionContainer = default!;
    [Dependency] private ItemToggleSystem _toggle = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] protected SharedPopupSystem Popup = default!;
    [Dependency] private SharedSpaceNinjaSystem _ninja = default!;
    [Dependency] private UseDelaySystem _useDelay = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<NinjaSuitComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<NinjaSuitComponent, ClothingGotEquippedEvent>(OnEquipped);
        SubscribeLocalEvent<NinjaSuitComponent, GetItemActionsEvent>(OnGetItemActions);
        SubscribeLocalEvent<NinjaSuitComponent, ToggleClothingCheckEvent>(OnCloakCheck);
        SubscribeLocalEvent<NinjaSuitComponent, CreateItemAttemptEvent>(OnCreateEquipmentAttempt);
        SubscribeLocalEvent<NinjaSuitComponent, ItemToggleActivateAttemptEvent>(OnActivateAttempt);
        SubscribeLocalEvent<NinjaSuitComponent, GotUnequippedEvent>(OnUnequipped);
    }

    private void OnEquipped(Entity<NinjaSuitComponent> ent, ref ClothingGotEquippedEvent args)
    {
        var user = args.Wearer;
        if (_ninja.NinjaQuery.TryComp(user, out var ninja))
            NinjaEquipped(ent, (user, ninja));
    }

    protected virtual void NinjaEquipped(Entity<NinjaSuitComponent> ent, Entity<SpaceNinjaComponent> user)
    {
        // mark the user as wearing this suit, used when being attacked among other things
        _ninja.AssignSuit(user, ent);
    }

    private void OnMapInit(Entity<NinjaSuitComponent> ent, ref MapInitEvent args)
    {
        var (uid, comp) = ent;
        _actionContainer.EnsureAction(uid, ref comp.RecallKatanaActionEntity, comp.RecallKatanaAction);
        _actionContainer.EnsureAction(uid, ref comp.EmpActionEntity, comp.EmpAction);
        // Corvax-Wega-Ninja-start
        _actionContainer.EnsureAction(uid, ref comp.SpiritFormActionEntity, comp.SpiritFormAction);
        _actionContainer.EnsureAction(uid, ref comp.ChainKunaiActionEntity, comp.ChainKunaiAction);
        _actionContainer.EnsureAction(uid, ref comp.SmokeScreenActionEntity, comp.SmokeScreenAction);
        _actionContainer.EnsureAction(uid, ref comp.EnergyClonesActionEntity, comp.EnergyClonesAction);
        _actionContainer.EnsureAction(uid, ref comp.EmergencyTeleportActionEntity, comp.EmergencyTeleportAction);
        _actionContainer.EnsureAction(uid, ref comp.AdrenalineBurstActionEntity, comp.AdrenalineBurstAction);
        _actionContainer.EnsureAction(uid, ref comp.HealingCocktailActionEntity, comp.HealingCocktailAction);
        _actionContainer.EnsureAction(uid, ref comp.EnergyNetActionEntity, comp.EnergyNetAction);
        _actionContainer.EnsureAction(uid, ref comp.ChameleonScannerActionEntity, comp.ChameleonScannerAction);
        _actionContainer.EnsureAction(uid, ref comp.DashActionEntity, comp.DashAction);
        // Corvax-Wega-Ninja-emd
        Dirty(uid, comp);
    }

    /// <summary>
    /// Add base abilities on equip. Selectable abilities are granted via SpiderOS activation.
    /// If SpiderOS is already activated (re-equip after activation), restore chosen abilities immediately.
    /// </summary>
    private void OnGetItemActions(Entity<NinjaSuitComponent> ent, ref GetItemActionsEvent args)
    {
        if (!_ninja.IsNinja(args.User))
            return;

        var comp = ent.Comp;
        args.AddAction(ref comp.RecallKatanaActionEntity, comp.RecallKatanaAction);
        // Corvax-Wega-Ninja-start
        // args.AddAction(ref comp.EmpActionEntity, comp.EmpAction);
        args.AddAction(ref comp.DashActionEntity, comp.DashAction);

        if (TryComp<SpiderOSComponent>(ent.Owner, out var spiderOS) && spiderOS.IsActivated)
            AddChosenActionsViaEvent(args, comp, spiderOS.AbilityChoices);
        // Corvax-Wega-Ninja-end
    }

    /// <summary>
    /// Only allow Phase Cloak when ninja has activated SpiderOS and chose Phase Cloak (row 1, choice 0).
    /// </summary>
    private void OnCloakCheck(Entity<NinjaSuitComponent> ent, ref ToggleClothingCheckEvent args)
    {
        // Corvax-Wega-Ninja-Edit-start
        if (!_ninja.IsNinja(args.User))
        {
            args.Cancelled = true;
            return;
        }

        if (TryComp<SpiderOSComponent>(ent.Owner, out var spiderOS))
        {
            // Block cloaking before SpiderOS activation
            if (!spiderOS.IsActivated)
            {
                args.Cancelled = true;
                return;
            }

            // Block cloaking when Phase Cloak wasn't chosen (row 1 != 0)
            if (spiderOS.AbilityChoices.Length > 1 && spiderOS.AbilityChoices[1] != 0)
                args.Cancelled = true;
        }
        // Corvax-Wega-Ninja-Edit-end
    }

    /// <summary>
    /// Any item creation dependent on the ninja suit requires the suit not being disabled!
    /// </summary>
    private void OnCreateEquipmentAttempt(Entity<NinjaSuitComponent> ent, ref CreateItemAttemptEvent args)
    {
        if (CheckDisabled(ent, args.User))
            args.Cancelled = true;
    }

    /// <summary>
    /// Call the shared and serverside code for when anyone unequips a suit.
    /// </summary>
    private void OnUnequipped(Entity<NinjaSuitComponent> ent, ref GotUnequippedEvent args)
    {
        var user = args.EquipTarget;
        if (_ninja.NinjaQuery.TryComp(user, out var ninja))
            UserUnequippedSuit(ent, (user, ninja));
    }

    /// <summary>
    /// Force uncloaks the user and disables suit abilities.
    /// </summary>
    public void RevealNinja(Entity<NinjaSuitComponent?> ent, EntityUid user, bool disable = true)
    {
        if (!Resolve(ent, ref ent.Comp))
            return;

        var uid = ent.Owner;
        var comp = ent.Comp;
        if (_toggle.TryDeactivate(uid, user) || !disable)
            return;

        // previously cloaked, disable abilities for a short time
        _audio.PlayPredicted(comp.RevealSound, uid, user);
        Popup.PopupEntity(Loc.GetString("ninja-revealed"), user, user, PopupType.MediumCaution);
        _useDelay.TryResetDelay(uid, id: comp.DisableDelayId);
    }

    private void OnActivateAttempt(Entity<NinjaSuitComponent> ent, ref ItemToggleActivateAttemptEvent args)
    {
        if (!_ninja.IsNinja(args.User))
        {
            args.Cancelled = true;
            return;
        }

        if (IsDisabled((ent, ent.Comp, null)))
        {
            args.Cancelled = true;
            args.Popup = Loc.GetString("ninja-suit-cooldown");
        }
    }

    /// <summary>
    /// Returns true if the suit is currently disabled
    /// </summary>
    public bool IsDisabled(Entity<NinjaSuitComponent?, UseDelayComponent?> ent)
    {
        if (!Resolve(ent, ref ent.Comp1, ref ent.Comp2))
            return false;

        return _useDelay.IsDelayed((ent, ent.Comp2), ent.Comp1.DisableDelayId);
    }

    protected bool CheckDisabled(Entity<NinjaSuitComponent> ent, EntityUid user)
    {
        if (IsDisabled((ent, ent.Comp, null)))
        {
            Popup.PopupEntity(Loc.GetString("ninja-suit-cooldown"), user, user, PopupType.Medium);
            return true;
        }

        return false;
    }

    /// <summary>
    /// Called when a suit is unequipped, not necessarily by a space ninja.
    /// In the future it might be changed to also have explicit deactivation via toggle.
    /// </summary>
    protected virtual void UserUnequippedSuit(Entity<NinjaSuitComponent> ent, Entity<SpaceNinjaComponent> user)
    {
        // mark the user as not wearing a suit
        _ninja.AssignSuit(user, null);
        // disable glove abilities
        if (user.Comp.Gloves is { } uid)
            _toggle.TryDeactivate(uid, user: user);
    }
}
