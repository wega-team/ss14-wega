using System.Numerics;
using Content.Shared.ActionBlocker;
using Content.Shared.Actions.Events;
using Content.Shared.CombatMode;
using Content.Shared.Effects;
using Content.Shared.Grab.Components;
using Content.Shared.Grab.Events;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Movement.Events;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Movement.Pulling.Events;
using Content.Shared.Movement.Pulling.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Content.Shared.Pulling.Events;
using Content.Shared.Standing;
using Content.Shared.Stunnable;
using Content.Shared.Throwing;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Events;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Player;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Shared.Grab.Systems;

/// <summary>
/// Pressing the pull key in combat mode initiates a grab instead of a pull.
/// Victims cannot move while grabbed (<see cref="GrabbedComponent"/>). They can
/// escape by pressing a movement key, with decreasing success chances as the grab
/// escalates through three phases.
/// Phase 3 raises <see cref="GrabPhaseEscalatedEvent"/>; the actual strangulation
/// effects (damage, mute, stutter, alert, disarm fail chance, virtual items) are
/// handled by listeners of that event, not by this system.
/// </summary>
public sealed partial class GrabSystem : EntitySystem
{
    [Dependency] private ActionBlockerSystem _actionBlocker = default!;
    [Dependency] private SharedCombatModeSystem _combatMode = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _xform = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private PullingSystem _pulling = default!;
    [Dependency] private SharedColorFlashEffectSystem _color = default!;
    [Dependency] private MovementSpeedModifierSystem _movementSpeed = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private ThrowingSystem _throwing = default!;
    [Dependency] private INetManager _net = default!;

    private static readonly SoundSpecifier GrabSound = new SoundPathSpecifier("/Audio/Effects/thudswoosh.ogg");
    private static readonly float[] EscapeChances = { 1.0f, 0.25f, 0.05f };

    private const float MaxGrabDistance = 1.5f;
    private const float EscapeCooldown = 0.5f;
    private const float PhaseChangeCooldown = 2.0f;
    private const float GrabThrowSpeed = 10f;
    private const float GrabThrownDuration = 1.5f;
    private const float WallKnockdownSeconds = 3f;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;

        // Deferred pull restarts — modifying component storage while iterating causes IndexOutOfRange.
        List<EntityUid>? toRelease = null;
        var grabberQuery = EntityQueryEnumerator<GrabbingComponent>();
        while (grabberQuery.MoveNext(out var grabber, out var grabbing))
        {
            if (!grabbing.NeedsPullRestart)
                continue;

            grabbing.NeedsPullRestart = false;
            if (!_pulling.TryStartPull(grabber, grabbing.Victim))
            {
                toRelease ??= new();
                toRelease.Add(grabber);
            }
        }

        if (toRelease != null)
        {
            foreach (var g in toRelease)
                ReleaseGrab(g);
        }

        // Clean up expired throw markers.
        var thrownQuery = EntityQueryEnumerator<GrabThrownComponent>();
        while (thrownQuery.MoveNext(out var thrownUid, out var thrown))
        {
            if (now >= thrown.ExpiresAt)
                RemCompDeferred<GrabThrownComponent>(thrownUid);
        }

        var query = EntityQueryEnumerator<GrabbedComponent>();
        while (query.MoveNext(out var victim, out var grabbed))
        {
            // Phase 0 means ReleaseGrab already fired but deferred removal hasn't run yet.
            if (grabbed.Phase == 0)
                continue;

            if (!Exists(grabbed.Grabber))
            {
                RemCompDeferred<GrabbedComponent>(victim);
                continue;
            }

            var grabberPos = _xform.GetWorldPosition(grabbed.Grabber);
            var victimPos = _xform.GetWorldPosition(victim);
            if ((grabberPos - victimPos).Length() > MaxGrabDistance)
                ReleaseGrab(grabbed.Grabber);
        }
    }

    #region Grab initiation

    [SubscribeLocalEvent]
    private void OnBeingPulledAttempt(EntityUid uid, MobStateComponent _, BeingPulledAttemptEvent args)
    {
        if (!_combatMode.IsInCombatMode(args.Puller))
            return;

        // A grabbed entity can't initiate its own grab on someone else.
        if (HasComp<GrabbedComponent>(args.Puller))
        {
            PopupGrab("grab-while-grabbed", args.Puller, args.Puller);
            args.Cancel();
            return;
        }

        // Skip our own follow-up pull (raised inside StartGrab / escalation).
        // Per-victim check — two simultaneous grabs don't interfere with each other.
        if (TryComp<GrabbedComponent>(uid, out var grabbed)
            && grabbed.IsInitiating
            && grabbed.Grabber == args.Puller)
            return;

        args.Cancel();

        var now = _timing.CurTime;
        if (grabbed != null && grabbed.Grabber == args.Puller)
        {
            if (TryComp<GrabbingComponent>(args.Puller, out var grabbing))
                TryEscalatePhase(args.Puller, uid, grabbed, grabbing, now);

            grabbed.IsInitiating = true;
            _pulling.TryStartPull(args.Puller, uid);
            grabbed.IsInitiating = false;
            return;
        }

        // Already grabbed by someone else — do nothing.
        if (HasComp<GrabbedComponent>(uid))
            return;

        StartGrab(args.Puller, uid, now);
    }

    private void StartGrab(EntityUid grabber, EntityUid victim, TimeSpan now)
    {
        var grabbed = EnsureComp<GrabbedComponent>(victim);
        grabbed.Grabber = grabber;

        var grabbing = EnsureComp<GrabbingComponent>(grabber);
        grabbing.Victim = victim;
        grabbing.NextPhaseChangeTime = now + TimeSpan.FromSeconds(PhaseChangeCooldown);

        _actionBlocker.UpdateCanMove(victim);

        _color.RaiseEffect(new Color(1f, 0.8f, 0f), new List<EntityUid> { victim }, Filter.Pvs(victim));

        // Raised before TryStartPull so IsBehindTarget checks run before entity rotations update.
        var ev = new GrabStartedEvent(victim);
        RaiseLocalEvent(grabber, ref ev);

        UpdateGrabSpeed(grabber, 1);

        _pulling.TryStartPull(grabber, victim);
        grabbed.IsInitiating = false;

        PlayGrabSound(grabber);
        PopupGrab("grab-start-grabber", grabber, grabber);
        PopupGrab("grab-start-victim", victim, victim);
    }

    /// <summary>
    /// Escalates the grab to the next phase.
    /// Returns true if the current pull-stop should be cancelled, false if the grabber
    /// should be allowed to release (already at max phase).
    /// </summary>
    private bool TryEscalatePhase(
        EntityUid grabber,
        EntityUid victim,
        GrabbedComponent grabbed,
        GrabbingComponent grabbing,
        TimeSpan now)
    {
        if (now < grabbing.NextPhaseChangeTime)
        {
            PopupGrab("grab-escalate-cooldown", grabber, grabber);
            return true;
        }

        if (grabbed.Phase >= 3)
        {
            PopupGrab("grab-max-phase", grabber, grabber);
            return false;
        }

        grabbed.Phase++;
        grabbing.NextPhaseChangeTime = now + TimeSpan.FromSeconds(PhaseChangeCooldown);

        // Notify systems (e.g. StrangulationSystem) about the new phase.
        var ev = new GrabPhaseEscalatedEvent(grabber, victim, grabbed.Phase);
        RaiseLocalEvent(victim, ref ev);

        _color.RaiseEffect(new Color(1f, 0.8f, 0f), new List<EntityUid> { victim }, Filter.Pvs(victim, entityManager: EntityManager));

        PlayGrabSound(grabber);
        PopupGrab("grab-phase-escalated-grabber", grabber, grabber, ("phase", grabbed.Phase));
        PopupGrab("grab-phase-escalated-victim", victim, victim, ("phase", grabbed.Phase));

        UpdateGrabSpeed(grabber, grabbed.Phase);

        return true;
    }

    #endregion

    #region Escape and defense

    [SubscribeLocalEvent]
    private void OnUpdateCanMove(EntityUid uid, GrabbedComponent component, UpdateCanMoveEvent args)
    {
        // Phase 0 = ReleaseGrab already fired; movement is unblocked.
        if (!component.Running || component.Phase == 0)
            return;

        args.Cancel();
    }

    [SubscribeLocalEvent]
    private void OnMoveInput(EntityUid uid, GrabbedComponent component, ref MoveInputEvent args)
    {
        if (!args.HasDirectionalMovement || component.Phase == 0)
            return;

        TryEscape(uid, component);
    }

    // Clicking the "Pulled" alert — treated as an escape attempt.
    // Always intercepts (Handled=true) to prevent the default free pull-stop.
    [SubscribeLocalEvent]
    private void OnGrabbedStopBeingPulledAlert(EntityUid uid, GrabbedComponent grabbed, ref StopBeingPulledAlertEvent args)
    {
        args.Handled = true;
        if (grabbed.Phase == 0)
            return;

        TryEscape(uid, grabbed);
    }

    private void TryEscape(EntityUid victim, GrabbedComponent grabbed)
    {
        var now = _timing.CurTime;
        if (now < grabbed.NextEscapeAttemptTime)
            return;

        grabbed.NextEscapeAttemptTime = now + TimeSpan.FromSeconds(EscapeCooldown);

        var grabber = grabbed.Grabber;
        if (_random.Prob(EscapeChances[grabbed.Phase - 1]))
        {
            PopupGrab("grab-escaped-grabber", grabber, grabber);
            PopupGrab("grab-escaped-victim", victim, victim);
            ReleaseGrab(grabber);
        }
        else
        {
            PopupGrab("grab-escape-failed", victim, victim);
        }
    }

    // Grabber presses the toggle-pull key while the grab is active.
    // In combat mode: escalate. Outside combat mode: let the pull stop (release via OnGrabberPullStopped).
    [SubscribeLocalEvent]
    private void OnGrabbedAttemptStopPull(EntityUid uid, GrabbedComponent grabbed, ref AttemptStopPullingEvent args)
    {
        if (args.User != grabbed.Grabber)
            return;

        if (!_combatMode.IsInCombatMode(grabbed.Grabber))
            return;

        if (!TryComp<GrabbingComponent>(grabbed.Grabber, out var grabbing))
            return;

        var cancelStop = TryEscalatePhase(grabbed.Grabber, uid, grabbed, grabbing, _timing.CurTime);
        if (cancelStop)
            args.Cancelled = true;
        else
            grabbing.PendingUserRelease = true;
    }

    // Victim cannot disarm their grabber to escape.
    [SubscribeLocalEvent]
    private static void OnGrabberDisarmAttempt(EntityUid _, GrabbingComponent grabbing, ref DisarmAttemptEvent args)
    {
        if (args.DisarmerUid == grabbing.Victim)
            args.Cancelled = true;
    }

    [SubscribeLocalEvent]
    private void OnGrabberDowned(EntityUid uid, GrabbingComponent component, DownedEvent args)
    {
        ReleaseGrab(uid);
    }

    [SubscribeLocalEvent]
    private void OnGrabberMobStateChanged(EntityUid uid, GrabbingComponent component, ref MobStateChangedEvent args)
    {
        if (args.NewMobState is not (MobState.Alive or MobState.PreCritical))
            ReleaseGrab(uid);
    }

    #endregion

    #region Pull management

    // Pull stopped outside the toggle-pull key (physics joint break, container insert, buckle, etc).
    // PendingUserRelease → intentional release at max phase.
    // In combat mode otherwise → restart the pull on next tick.
    // Outside combat mode → release so the victim isn't left movement-locked.
    [SubscribeLocalEvent]
    private void OnGrabberPullStopped(EntityUid uid, GrabbingComponent grabbing, PullStoppedMessage args)
    {
        if (args.PullerUid != uid)
            return;

        if (grabbing.LifeStage >= ComponentLifeStage.Stopping)
            return;

        if (grabbing.PendingUserRelease)
        {
            ReleaseGrab(uid);
            return;
        }

        if (!_combatMode.IsInCombatMode(uid))
        {
            ReleaseGrab(uid);
            return;
        }

        // Defer restart — avoid re-entrant TryStartPull inside StopPulling's call chain.
        grabbing.NeedsPullRestart = true;
    }

    #endregion

    #region Release

    /// <summary>
    /// Releases the grab initiated by <paramref name="grabber"/>.
    /// Uses deferred removal — safe to call from within event handlers.
    /// Raises <see cref="GrabReleasedEvent"/> so dependent systems (strangulation) can clean up.
    /// </summary>
    public void ReleaseGrab(EntityUid grabber)
    {
        if (!TryComp<GrabbingComponent>(grabber, out var grabbing))
            return;

        // Guard against re-entrant calls (e.g. from virtual item deletion cascades).
        if (grabbing.IsReleasing)
            return;

        grabbing.IsReleasing = true;
        UpdateGrabSpeed(grabber, 0);

        var victim = grabbing.Victim;

        if (TryComp<GrabbedComponent>(victim, out var grabbed))
        {
            grabbed.Phase = 0;
            _actionBlocker.UpdateCanMove(victim);
        }

        // Notify dependent systems (strangulation) that the grab ended.
        var ev = new GrabReleasedEvent(grabber, victim);
        RaiseLocalEvent(victim, ref ev);

        // LifeStage >= Stopping means we arrived via an external cascade; RemCompDeferred was
        // already called and calling it again would hit _deleteSet.Add → assert.
        if (grabbing.LifeStage < ComponentLifeStage.Stopping)
            RemCompDeferred<GrabbingComponent>(grabber);
    }

    #endregion

    #region Throw

    /// <summary>
    /// Throws the grabbed victim toward <paramref name="targetCoords"/>.
    /// Returns true if the throw happened (phase >= 2).
    /// </summary>
    public bool TryThrowGrabbed(EntityUid grabber, EntityCoordinates targetCoords)
    {
        if (!TryComp<GrabbingComponent>(grabber, out var grabbing))
            return false;

        var victim = grabbing.Victim;
        if (!TryComp<GrabbedComponent>(victim, out var grabbed) || grabbed.Phase < 2)
            return false;

        var grabberPos = _xform.GetWorldPosition(grabber);
        var targetPos = _xform.ToMapCoordinates(targetCoords).Position;
        var direction = targetPos - grabberPos;

        if (direction == Vector2.Zero)
            direction = _xform.GetWorldPosition(victim) - grabberPos;

        if (direction == Vector2.Zero)
            return false;

        var length = direction.Length();
        var distance = MathF.Min(length, 6f);
        direction = direction / length * distance;

        ReleaseGrab(grabber);

        _throwing.TryThrow(victim, direction, GrabThrowSpeed, grabber, recoil: false, playSound: false, doSpin: false);

        var thrown = EnsureComp<GrabThrownComponent>(victim);
        thrown.ExpiresAt = _timing.CurTime + TimeSpan.FromSeconds(GrabThrownDuration);

        PlayGrabSound(grabber);
        PopupGrab("grab-throw-victim", victim, victim);
        return true;
    }

    [SubscribeLocalEvent]
    private void OnGrabThrownCollide(EntityUid uid, GrabThrownComponent comp, ref StartCollideEvent args)
    {
        if (!args.OtherFixture.Hard || args.OtherBody.BodyType != BodyType.Static)
            return;

        RemCompDeferred<GrabThrownComponent>(uid);

        if (TryComp<PhysicsComponent>(uid, out var body))
            _physics.SetLinearVelocity(uid, Vector2.Zero, body: body);

        _stun.TryKnockdown(uid, TimeSpan.FromSeconds(WallKnockdownSeconds), true);
        PopupGrab("grab-throw-wall-hit", uid, uid);
    }

    #endregion

    #region Movement

    private void UpdateGrabSpeed(EntityUid grabber, int phase)
    {
        if (!TryComp<PullerComponent>(grabber, out var puller))
            return;

        var mod = phase switch
        {
            1 => 1.0f,
            2 => 0.7f,
            3 => 0.4f,
            _ => (float?)null,
        };

        puller.GrabWalkMod = mod;
        puller.GrabSprintMod = mod;
        Dirty(grabber, puller);

        _movementSpeed.RefreshMovementSpeedModifiers(grabber);
    }

    #endregion

    #region Shutdown cleanup

    [SubscribeLocalEvent]
    private void OnGrabbedShutdown(EntityUid uid, GrabbedComponent component, ComponentShutdown args)
    {
        _actionBlocker.UpdateCanMove(uid);

        // Cascade only if GrabbingComponent isn't already stopping — avoids double RemCompDeferred.
        // Running is still true during Stopping, so check LifeStage directly.
        if (Exists(component.Grabber) && TryComp<GrabbingComponent>(component.Grabber, out var grabbing)
            && grabbing.LifeStage < ComponentLifeStage.Stopping && grabbing.Victim == uid)
        {
            RemCompDeferred<GrabbingComponent>(component.Grabber);
        }
    }

    [SubscribeLocalEvent]
    private void OnGrabbingShutdown(EntityUid uid, GrabbingComponent component, ComponentShutdown args)
    {
        if (TryComp<PullableComponent>(component.Victim, out var pullable) && pullable.Puller == uid)
            _pulling.TryStopPull(component.Victim, pullable);

        // Deferred — this may fire while a GrabbedComponent event (e.g. MoveInputEvent) is active,
        // and immediate removal would corrupt the component storage iterator.
        if (TryComp<GrabbedComponent>(component.Victim, out var grabbed) && grabbed.Grabber == uid)
            RemCompDeferred<GrabbedComponent>(component.Victim);
    }

    #endregion

    #region Helpers

    /// <summary>
    /// Plays the grab thud sound. Server only, because PlayPvs from a shared system
    /// would also fire locally on the client and double the sound.
    /// </summary>
    private void PlayGrabSound(EntityUid grabber)
    {
        if (!_net.IsServer)
            return;

        _audio.PlayPvs(GrabSound, grabber, AudioParams.Default.WithVariation(0.025f).WithVolume(5f));
    }

    /// <summary>
    /// Shows a localized popup to the given recipient. Server only, because PopupEntity
    /// from a shared system would also fire locally on the client and double the popup.
    /// </summary>
    private void PopupGrab(string locKey, EntityUid target, EntityUid recipient)
    {
        if (!_net.IsServer)
            return;

        _popup.PopupEntity(Loc.GetString(locKey), target, recipient);
    }

    /// <inheritdoc cref="PopupGrab(string, EntityUid, EntityUid)"/>
    /// <param name="args">Localization arguments for the key.</param>
    private void PopupGrab(string locKey, EntityUid target, EntityUid recipient, params (string Key, object Value)[] args)
    {
        if (!_net.IsServer)
            return;

        _popup.PopupEntity(Loc.GetString(locKey, args), target, recipient);
    }

    #endregion
}
