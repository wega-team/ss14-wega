using Content.Shared._Wega.AutoDust;
using Content.Shared.Actions;
using Content.Shared.IdentityManagement;
using Content.Shared.Mobs;
using Content.Shared.Popups;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server._Wega.AutoDust;

public sealed partial class AutoDustSystem : EntitySystem
{
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    private static readonly EntProtoId ActionProto = "ActionNinjaAutoDust";
    private static readonly EntProtoId AshProto = "Ash";

    [SubscribeLocalEvent]
    private void OnStartup(Entity<AutoDustComponent> ent, ref ComponentStartup args)
    {
        _actions.AddAction(ent.Owner, ref ent.Comp.ActionEntity, ActionProto);
    }

    [SubscribeLocalEvent]
    private void OnShutdown(Entity<AutoDustComponent> ent, ref ComponentShutdown args)
    {
        _actions.RemoveAction(ent.Owner, ent.Comp.ActionEntity);
    }

    [SubscribeLocalEvent]
    private void OnMobStateChanged(Entity<AutoDustComponent> ent, ref MobStateChangedEvent args)
    {
        if (TerminatingOrDeleted(ent.Owner))
            return;

        if (!ShouldDust(ent.Comp.Trigger, args.NewMobState))
            return;

        DustEntity(ent.Owner);
    }

    [SubscribeLocalEvent]
    private void OnToggle(ToggleAutoDustEvent args)
    {
        if (args.Handled)
            return;

        var performer = args.Performer;
        if (TerminatingOrDeleted(performer) || !TryComp<AutoDustComponent>(performer, out var comp))
            return;

        args.Handled = true;
        comp.Trigger = comp.Trigger switch
        {
            AutoDustTrigger.Disabled => AutoDustTrigger.OnDeath,
            AutoDustTrigger.OnDeath => AutoDustTrigger.OnCrit,
            _ => AutoDustTrigger.Disabled,
        };

        var msg = comp.Trigger switch
        {
            AutoDustTrigger.OnDeath => Loc.GetString("auto-dust-mode-on-death"),
            AutoDustTrigger.OnCrit => Loc.GetString("auto-dust-mode-on-crit"),
            _ => Loc.GetString("auto-dust-mode-disabled"),
        };

        _popup.PopupEntity(msg, performer, performer, PopupType.Large);
    }

    /// <summary>
    /// Turns the entity to ash immediately. Safe to call externally (e.g. SpiderOS protection).
    /// No-op if the entity is already being deleted.
    /// </summary>
    public void DustEntity(EntityUid uid)
    {
        var name = Identity.Name(uid, EntityManager);
        var ash = SpawnAtPosition(AshProto, Transform(uid).Coordinates);
        _popup.PopupEntity(Loc.GetString("auto-dust-dusted", ("name", name)), ash, Filter.Pvs(ash),
            true, PopupType.SmallCaution);

        QueueDel(uid);
    }

    private static bool ShouldDust(AutoDustTrigger trigger, MobState newState) => trigger switch
    {
        AutoDustTrigger.OnDeath => newState == MobState.Dead,
        // Also fires on Dead so instant kills (suicide) are caught even when Crit is skipped.
        AutoDustTrigger.OnCrit => newState == MobState.Critical || newState == MobState.Dead,
        _ => false,
    };
}
