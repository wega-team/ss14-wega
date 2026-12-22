using Content.Shared.ActionBlocker;
using Content.Shared.Administration.Logs;
using Content.Shared.Buckle.Components;
using Content.Shared.CombatMode.Pacification;
using Content.Shared.Database;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.DoAfter;
using Content.Shared.DragDrop;
using Content.Shared.IdentityManagement;
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Events;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Movement.Pulling.Systems;
using Content.Shared.Popups;
using Content.Shared.Pulling.Events;
using Content.Shared.Stunnable;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Network;
using Robust.Shared.Timing;

namespace Content.Shared.HangedMan;

public sealed partial class SharedHangedManSystem : EntitySystem
{
    [Dependency] private ISharedAdminLogManager _adminLogger = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ActionBlockerSystem _actionBlocker = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private PullingSystem _pulling = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private SharedAudioSystem _audio = default!;

    private const string NeckSlot = "neck";

    public override void Initialize()
    {
        base.Initialize();

        // Structure: drag a mob onto it to hang them.
        SubscribeLocalEvent<HangedManStructureComponent, CanDropTargetEvent>(OnCanDropTarget);
        SubscribeLocalEvent<HangedManStructureComponent, DragDropTargetEvent>(OnDragDropTarget);
        SubscribeLocalEvent<HangedManStructureComponent, HangDoAfterEvent>(OnHangDoAfter);

        SubscribeLocalEvent<HangedManComponent, GotUnequippedEvent>(OnGotUnequipped);

        SubscribeLocalEvent<HangedManVictimComponent, AnchorStateChangedEvent>(OnVictimAnchorChanged);
        SubscribeLocalEvent<HangedManVictimComponent, ComponentStartup>(OnVictimStartup);
        SubscribeLocalEvent<HangedManVictimComponent, ComponentShutdown>(OnVictimShutdown);
        SubscribeLocalEvent<HangedManVictimComponent, UpdateCanMoveEvent>(OnVictimUpdateCanMove);
        SubscribeLocalEvent<HangedManVictimComponent, BeingPulledAttemptEvent>(OnVictimBeingPulled);
        SubscribeLocalEvent<HangedManVictimComponent, BuckleAttemptEvent>(OnVictimBuckleAttempt);
        SubscribeLocalEvent<HangedManVictimComponent, ContainerGettingInsertedAttemptEvent>(OnVictimInsertAttempt);
    }

    #region Structure

    private void OnCanDropTarget(Entity<HangedManStructureComponent> ent, ref CanDropTargetEvent args)
    {
        if (args.Handled)
            return;

        args.CanDrop = CanHang(ent, args.User, args.Dragged);
        args.Handled = true;
    }

    private void OnDragDropTarget(Entity<HangedManStructureComponent> ent, ref DragDropTargetEvent args)
    {
        if (args.Handled || !CanHang(ent, args.User, args.Dragged))
            return;

        args.Handled = true;

        if (!_doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager,
            args.User,
            ent.Comp.HangDelay,
            new HangDoAfterEvent(),
            ent,
            target: args.Dragged)
        {
            BreakOnDamage = true,
            BreakOnMove = true,
            NeedHand = true,
        }))
            return;

        if (args.User == args.Dragged)
            _popup.PopupEntity(
                Loc.GetString("hangedman-begin-hang-self"),
                Loc.GetString("hangedman-begin-hang-self-observers", ("user", Identity.Entity(args.User, EntityManager))),
                ent, args.User, PopupType.LargeCaution);
        else
            _popup.PopupEntity(
                Loc.GetString("hangedman-begin-hang-self-other", ("target", Identity.Entity(args.Dragged, EntityManager))),
                Loc.GetString("hangedman-begin-hang-other",
                    ("user", Identity.Entity(args.User, EntityManager)),
                    ("target", Identity.Entity(args.Dragged, EntityManager))),
                ent, args.User, PopupType.LargeCaution);
    }

    private void OnHangDoAfter(Entity<HangedManStructureComponent> ent, ref HangDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || args.Target is not { } victim || !CanHang(ent, args.Args.User, victim))
            return;

        args.Handled = true;

        // Mutations are server authoritative.
        if (_net.IsClient)
            return;

        // Knock the existing neck item to the floor if the slot is occupied.
        if (_inventory.TryGetSlotEntity(victim, NeckSlot, out _)
            && !_inventory.TryUnequip(args.Args.User, victim, NeckSlot, out _, reparent: true))
            return;

        var structureCoords = Transform(ent).Coordinates;
        var cloak = Spawn(ent.Comp.Cloak, structureCoords);

        if (!_inventory.TryEquip(args.Args.User, victim, cloak, NeckSlot, silent: true))
        {
            Del(cloak);
            return;
        }

        if (TryComp<PullableComponent>(victim, out var pullable))
            _pulling.TryStopPull(victim, pullable);

        _transform.SetCoordinates(victim, structureCoords);
        var hanged = EnsureComp<HangedManVictimComponent>(victim);
        hanged.HangedBy = args.Args.User;
        hanged.NextDamage = _timing.CurTime + hanged.DamageInterval;
        _audio.PlayPvs(Comp<HangedManComponent>(cloak).HangSound, victim);
        _popup.PopupEntity(Loc.GetString("hangedman-hanged-self"),
            Loc.GetString("hangedman-hanged-other", ("target", Identity.Entity(victim, EntityManager))),
            victim, victim, PopupType.LargeCaution);

        _adminLogger.Add(LogType.Action, LogImpact.High,
            $"{ToPrettyString(args.Args.User):user} hanged {ToPrettyString(victim):target}");

        QueueDel(ent);
    }

    #endregion

    #region Cloak

    private void OnGotUnequipped(Entity<HangedManComponent> ent, ref GotUnequippedEvent args)
    {
        // Server authoritative: deletion and component removal are replicated to the client.
        if (args.Slot != NeckSlot || _net.IsClient)
            return;

        RemComp<HangedManVictimComponent>(args.EquipTarget);

        // The noose vanishes once removed.
        QueueDel(ent);
    }

    #endregion

    #region Victim

    private void OnVictimStartup(Entity<HangedManVictimComponent> ent, ref ComponentStartup args)
    {
        _actionBlocker.UpdateCanMove(ent);

        if (!_net.IsServer)
            return;

        // Anchor so the victim cannot be shoved around by lockers, other mobs, etc.
        _transform.AnchorEntity(ent.Owner);
    }

    private void OnVictimAnchorChanged(Entity<HangedManVictimComponent> ent, ref AnchorStateChangedEvent args)
    {
        if (_net.IsClient || args.Anchored || ent.Comp.LifeStage > ComponentLifeStage.Running || TerminatingOrDeleted(ent))
            return;

        RemoveNoose(ent);
    }

    private void OnVictimShutdown(Entity<HangedManVictimComponent> ent, ref ComponentShutdown args)
    {
        _actionBlocker.UpdateCanMove(ent);

        if (!_net.IsServer)
            return;

        if (TerminatingOrDeleted(ent.Owner))
            return;

        if (Transform(ent.Owner).Anchored)
            _transform.Unanchor(ent.Owner);

        // Drop to the ground once released from the noose.
        _stun.TryKnockdown(ent.Owner, TimeSpan.FromSeconds(3), refresh: true);
    }

    private void OnVictimUpdateCanMove(Entity<HangedManVictimComponent> ent, ref UpdateCanMoveEvent args)
    {
        // Don't block while the component is being removed, otherwise the
        // re-evaluation during shutdown leaves CanMove cached as false forever.
        if (ent.Comp.LifeStage > ComponentLifeStage.Running)
            return;

        args.Cancel();
    }

    private void OnVictimBeingPulled(Entity<HangedManVictimComponent> ent, ref BeingPulledAttemptEvent args)
    {
        args.Cancel();
    }

    // Can't sit a hanged victim down on a chair.
    private void OnVictimBuckleAttempt(Entity<HangedManVictimComponent> ent, ref BuckleAttemptEvent args)
    {
        args.Cancelled = true;
    }

    // Can't stuff a hanged victim into a trash bin, locker, etc.
    private void OnVictimInsertAttempt(Entity<HangedManVictimComponent> ent, ref ContainerGettingInsertedAttemptEvent args)
    {
        args.Cancel();
    }

    /// <summary>
    /// Forcibly removes the noose from a victim. Unequipping it triggers
    /// <see cref="OnGotUnequipped"/>, which cleans up the victim state and deletes it.
    /// Server authoritative.
    /// </summary>
    public void RemoveNoose(Entity<HangedManVictimComponent> ent)
    {
        if (_net.IsClient)
            return;

        if (_inventory.TryGetSlotEntity(ent, NeckSlot, out var item) && HasComp<HangedManComponent>(item))
            _inventory.TryUnequip(ent, NeckSlot, out _, force: true, reparent: true);
    }

    #endregion

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_net.IsClient)
            return;

        var query = EntityQueryEnumerator<HangedManVictimComponent>();
        while (query.MoveNext(out var uid, out var victim))
        {
            if (_timing.CurTime < victim.NextDamage)
                continue;

            victim.NextDamage = _timing.CurTime + victim.DamageInterval;

            if (_mobState.IsDead(uid))
                continue;

            _damageable.TryChangeDamage(uid, victim.Damage, ignoreResistances: true, origin: victim.HangedBy);
        }
    }

    private bool CanHang(Entity<HangedManStructureComponent> ent, EntityUid user, EntityUid target)
    {
        if (!Transform(ent).Anchored || EntityManager.IsQueuedForDeletion(ent))
            return false;

        if (user != target && HasComp<PacifiedComponent>(user))
            return false;

        return !HasComp<HangedManVictimComponent>(target)
            && HasComp<InventoryComponent>(target)
            && _inventory.HasSlot(target, NeckSlot);
    }
}
