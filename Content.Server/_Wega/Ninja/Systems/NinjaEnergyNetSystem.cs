using Content.Shared.Damage.Systems;
using Content.Shared.Mobs.Components;
using Content.Shared.Ninja.Components;
using Content.Shared.Popups;
using Content.Shared.Timing.Components;
using Content.Shared.Timing.Systems;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server.Ninja.Systems;

/// <summary>
/// Server-side logic for the Energy Net ability:
/// - Casts the net on a mob (WorldTargetAction clicking near a mob).
/// - Redirects non-caster melee damage from the netted target to the net entity.
/// - Cleans up EnergyNettedComponent when the net is destroyed.
/// </summary>
public sealed partial class NinjaEnergyNetSystem : EntitySystem
{
    [Dependency] private NinjaCloakSystem _cloak = default!;
    [Dependency] private SpaceNinjaSystem _ninja = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private UseDelaySystem _useDelay = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private DamageableSystem _damageable = default!;

    private const float EnergyNetCharge = 200f;
    private const string SuitDisableDelayId = "suit_powers";
    private const float TargetSearchRadius = 0.5f;

    private static readonly EntProtoId NetProto = "EnergyNet";

    private static readonly SoundSpecifier NetThrowSound =
        new SoundPathSpecifier("/Audio/Effects/sparks4.ogg");

    #region Casting

    [SubscribeLocalEvent]
    private void OnEnergyNet(Entity<NinjaSuitComponent> ent, ref NinjaEnergyNetEvent args)
    {
        var user = args.Performer;

        if (_cloak.TryRevealCloak(user))
            return;

        if (TryComp<UseDelayComponent>(ent, out var delay) &&
            _useDelay.IsDelayed((ent, delay), SuitDisableDelayId))
            return;

        var target = FindTarget(args.Target, user);
        if (target == null)
            return;

        if (HasComp<EnergyNettedComponent>(target.Value))
        {
            _popup.PopupEntity(Loc.GetString("energy-net-already-netted"), user, user);
            return;
        }

        if (!_ninja.TryUseCharge(user, EnergyNetCharge))
        {
            _popup.PopupEntity(Loc.GetString("ninja-no-power"), user, user);
            return;
        }

        ApplyNet(user, target.Value);

        // Only now (a net was actually cast) does the ability go on cooldown.
        // Before this point the action system sees no Handled=true and doesn't start the delay.
        args.Handled = true;
    }

    /// <summary>
    /// Returns the first mob (other than <paramref name="user"/>) found at the clicked position,
    /// or null if the click missed every mob.
    /// </summary>
    private EntityUid? FindTarget(EntityCoordinates clicked, EntityUid user)
    {
        var targetCoords = _transform.ToMapCoordinates(clicked);
        foreach (var (mob, _) in _lookup.GetEntitiesInRange<MobStateComponent>(targetCoords, TargetSearchRadius))
        {
            if (mob == user)
                continue;

            return mob;
        }

        return null;
    }

    /// <summary>
    /// Spawns the net on <paramref name="target"/>, links both components, plays the throw
    /// sound, and shows the player-facing popup.
    /// </summary>
    private void ApplyNet(EntityUid user, EntityUid target)
    {
        _audio.PlayPvs(NetThrowSound, user);

        var net = SpawnAtPosition(NetProto, _transform.GetMoverCoordinates(target));

        var netComp = EnsureComp<EnergyNetComponent>(net);
        netComp.Target = target;
        Dirty(net, netComp);

        var nettedComp = EnsureComp<EnergyNettedComponent>(target);
        nettedComp.Caster = user;
        nettedComp.NetEntity = net;
        Dirty(target, nettedComp);

        ApplyBeam(user, target);

        _popup.PopupEntity(Loc.GetString("energy-net-trapped"), target, PopupType.LargeCaution);
    }

    /// <summary>
    /// Attaches the client-drawn green beam between <paramref name="caster"/> and <paramref name="target"/>,
    /// scheduled to be removed after 2 seconds.
    /// </summary>
    private void ApplyBeam(EntityUid caster, EntityUid target)
    {
        var beam = EnsureComp<EnergyNetBeamComponent>(target);
        beam.Caster = caster;
        Dirty(target, beam);

        Timer.Spawn(TimeSpan.FromSeconds(2),
            () =>
        {
            if (Exists(target))
                RemComp<EnergyNetBeamComponent>(target);
        });
    }

    #endregion

    #region Damage redirect

    /// <summary>
    /// When a non-caster hits the netted target, redirect the damage to the net entity.
    /// SharedEnergyNetSystem has already cancelled the damage on the target side; here we
    /// apply the same damage to the net so it can be destroyed.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnNettedDamage(Entity<EnergyNettedComponent> ent, ref BeforeDamageChangedEvent args)
    {
        if (ent.Comp.Caster != null && args.Origin == ent.Comp.Caster)
            return; // ninja caster hits through — do nothing

        // Always cancel damage to the netted target from non-casters.
        args.Cancelled = true;

        if (ent.Comp.NetEntity is not { } net || !Exists(net))
            return;

        // Mirror the attempted damage onto the net so it can be broken.
        _damageable.TryChangeDamage(net, args.Damage, ignoreResistances: true);
    }

    #endregion

    #region Cleanup

    [SubscribeLocalEvent]
    private void OnNetShutdown(Entity<EnergyNetComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Comp.Target is not { } target || !Exists(target))
            return;

        RemComp<EnergyNettedComponent>(target);
    }

    #endregion
}
