using Content.Shared.CombatMode.Pacification;
using Content.Shared.Inventory.Events;
using Content.Shared.Movement.Systems;
using Content.Shared.Ninja.Components;
using Content.Shared.Physics;
using Content.Shared.Popups;
using Content.Shared.Power.EntitySystems;
using Content.Shared.Timing.Components;
using Content.Shared.Timing.Systems;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using System.Linq;

namespace Content.Server.Ninja.Systems;

/// <summary>
/// Handles the Spirit Form ability: phase through walls while draining 2% of max battery charge per second.
/// </summary>
public sealed partial class NinjaSpiritFormSystem : EntitySystem
{
    [Dependency] private NinjaCloakSystem _cloak = default!;
    [Dependency] private SharedBatterySystem _battery = default!;
    [Dependency] private MovementSpeedModifierSystem _movementSpeed = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SpaceNinjaSystem _ninja = default!;
    [Dependency] private UseDelaySystem _useDelay = default!;

    private const string SuitDisableDelayId = "suit_powers";

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<NinjaSuitComponent, SpiritFormComponent>();
        while (query.MoveNext(out var uid, out var suit, out var form))
        {
            if (!form.Active)
                continue;

            var user = Transform(uid).ParentUid;
            if (!_ninja.NinjaQuery.HasComp(user))
                continue;

            if (!_ninja.GetNinjaBattery(user, out var battUid, out var battComp))
                continue;

            var drain = battComp.MaxCharge * form.DrainRate * frameTime;
            if (!_battery.TryUseCharge((battUid.Value, battComp), drain))
                Deactivate((uid, suit, form), user, outOfPower: true);
        }
    }

    #region Toggle

    [SubscribeLocalEvent]
    private void OnToggle(Entity<NinjaSuitComponent> ent, ref ToggleSpiritFormEvent args)
    {
        if (!TryComp<SpiritFormComponent>(ent, out var form))
            return;

        var user = args.Performer;
        if (!form.Active && _cloak.TryRevealCloak(user))
            return;

        args.Handled = true;

        // Respect the suit's 5-sec post-hit disable.
        if (TryComp<UseDelayComponent>(ent, out var delay) &&
            _useDelay.IsDelayed((ent, delay), SuitDisableDelayId))
        {
            _popup.PopupEntity(Loc.GetString("ninja-suit-cooldown"), user, user);
            return;
        }

        if (form.Active)
            Deactivate((ent, ent.Comp, form), user);
        else
            Activate((ent, ent.Comp, form), user);
    }

    [SubscribeLocalEvent]
    private void OnUnequipped(Entity<SpiritFormComponent> ent, ref GotUnequippedEvent args)
    {
        if (!ent.Comp.Active || !TryComp<NinjaSuitComponent>(ent, out var suit))
            return;

        Deactivate((ent, suit, ent.Comp), args.EquipTarget);
    }

    #endregion

    #region Activation

    private void Activate(Entity<NinjaSuitComponent, SpiritFormComponent> ent, EntityUid user)
    {
        var form = ent.Comp2;

        // Check spirit-form-specific cooldown (separate from the suit's general use delay).
        if (TryComp<UseDelayComponent>(ent, out var delay) &&
            _useDelay.IsDelayed((ent, delay), form.CooldownDelayId))
        {
            _popup.PopupEntity(Loc.GetString("ninja-spirit-form-cooldown"), user, user);
            return;
        }

        if (!HasCharge(user))
        {
            _popup.PopupEntity(Loc.GetString("ninja-no-power"), user, user);
            return;
        }

        ApplyGhostCollision(user, form);
        ApplyPacifism(user, form);

        form.Active = true;
        Dirty(ent.Owner, form);
        _movementSpeed.RefreshMovementSpeedModifiers(user);
        _popup.PopupEntity(Loc.GetString("ninja-spirit-form-activate"), user, user);
    }

    /// <summary>
    /// Deactivates spirit form: restores the user's collision, removes pacifism,
    /// and starts the 25-sec cooldown. Safe to call when already inactive.
    /// </summary>
    private void Deactivate(Entity<NinjaSuitComponent, SpiritFormComponent> ent, EntityUid user, bool outOfPower = false)
    {
        var form = ent.Comp2;

        RestoreCollision(user, form);
        RemovePacifism(user, form);

        form.Active = false;
        Dirty(ent.Owner, form);
        _movementSpeed.RefreshMovementSpeedModifiers(user);

        StartCooldown(ent.Owner, form);

        var message = outOfPower ? "ninja-spirit-form-no-power" : "ninja-spirit-form-deactivate";
        _popup.PopupEntity(Loc.GetString(message), user, user);
    }

    #endregion

    #region Movement

    [SubscribeLocalEvent]
    private void OnRefreshSpeed(Entity<SpaceNinjaComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        if (ent.Comp.Suit is not { } suitUid)
            return;

        if (!TryComp<SpiritFormComponent>(suitUid, out var form) || !form.Active)
            return;

        args.ModifySpeed(form.SpeedModifier, form.SpeedModifier);
    }

    #endregion

    #region Helpers

    /// <summary>
    /// Returns true if <paramref name="user"/>'s bound ninja battery currently has any charge.
    /// </summary>
    private bool HasCharge(EntityUid user)
    {
        if (!_ninja.GetNinjaBattery(user, out var battUid, out var battComp))
            return false;

        return _battery.GetChargeLevel((battUid.Value, battComp)) > 0;
    }

    /// <summary>
    /// Saves the user's current collision mask/layer on <paramref name="form"/> and switches them
    /// to <see cref="CollisionGroup.GhostImpassable"/> so they can phase through walls.
    /// Does nothing if the user has no fixtures or physics.
    /// </summary>
    private void ApplyGhostCollision(EntityUid user, SpiritFormComponent form)
    {
        if (!TryComp<FixturesComponent>(user, out var fixtures) ||
            !TryComp<PhysicsComponent>(user, out var physics))
            return;

        var pair = fixtures.Fixtures.FirstOrDefault();
        if (pair.Value == null)
            return;

        form.OriginalCollisionMask = pair.Value.CollisionMask;
        form.OriginalCollisionLayer = pair.Value.CollisionLayer;

        _physics.SetCollisionMask(user, pair.Key, pair.Value, (int)CollisionGroup.GhostImpassable, fixtures, physics);
        _physics.SetCollisionLayer(user, pair.Key, pair.Value, (int)CollisionGroup.GhostImpassable, fixtures, physics);
    }

    /// <summary>
    /// Restores the collision mask/layer that <see cref="ApplyGhostCollision"/> saved on
    /// <paramref name="form"/>. No-op when the form has no saved collision state.
    /// </summary>
    private void RestoreCollision(EntityUid user, SpiritFormComponent form)
    {
        if (form.OriginalCollisionMask is not { } mask)
            return;

        if (TryComp<FixturesComponent>(user, out var fixtures) &&
            TryComp<PhysicsComponent>(user, out var physics))
        {
            var pair = fixtures.Fixtures.FirstOrDefault();
            if (pair.Value != null)
            {
                _physics.SetCollisionMask(user, pair.Key, pair.Value, mask, fixtures, physics);
                _physics.SetCollisionLayer(user, pair.Key, pair.Value, form.OriginalCollisionLayer!.Value, fixtures, physics);
            }
        }

        form.OriginalCollisionMask = null;
        form.OriginalCollisionLayer = null;
    }

    /// <summary>
    /// Adds <see cref="PacifiedComponent"/> to <paramref name="user"/> if not already present,
    /// and records on <paramref name="form"/> that we were the ones who added it, so
    /// <see cref="RemovePacifism"/> only removes it when appropriate.
    /// </summary>
    private void ApplyPacifism(EntityUid user, SpiritFormComponent form)
    {
        if (HasComp<PacifiedComponent>(user))
            return;

        EnsureComp<PacifiedComponent>(user);
        form.AddedPacifism = true;
    }

    private void RemovePacifism(EntityUid user, SpiritFormComponent form)
    {
        if (!form.AddedPacifism)
            return;

        RemComp<PacifiedComponent>(user);
        form.AddedPacifism = false;
    }

    /// <summary>
    /// Starts the spirit-form-specific cooldown (<see cref="SpiritFormComponent.CooldownDelayId"/>)
    /// with length <see cref="SpiritFormComponent.CooldownTime"/>.
    /// </summary>
    private void StartCooldown(EntityUid suitUid, SpiritFormComponent form)
    {
        var useDelay = EnsureComp<UseDelayComponent>(suitUid);
        _useDelay.SetLength((suitUid, useDelay), form.CooldownTime, id: form.CooldownDelayId);
        _useDelay.TryResetDelay((suitUid, useDelay), id: form.CooldownDelayId);
    }

    #endregion
}
