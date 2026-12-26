using Content.Server.Chat.Managers;
using Content.Server.DoAfter;
using Content.Server.Ninja.Components;
using Content.Server.Objectives.Systems;
using Content.Server.Silicons.Laws;
using Content.Shared.Chat;
using Content.Shared.DoAfter;
using Content.Shared.Interaction;
using Content.Shared.Mind;
using Content.Shared.Ninja.Components;
using Content.Shared.Ninja.Systems;
using Content.Shared.NPC.Prototypes;
using Content.Shared.NPC.Systems;
using Content.Shared.Popups;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.Silicons.Laws;
using Content.Shared.Xenoborgs.Components;
using Robust.Server.Player;
using Robust.Shared.Audio;
using Robust.Shared.Containers;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server.Ninja.Systems;

/// <summary>
/// Handles the ninja objective to steal a borg brain and convert it to a ninja borg.
/// </summary>
public sealed partial class NinjaBorgStealSystem : EntitySystem
{
    [Dependency] private DoAfterSystem _doAfter = default!;
    [Dependency] private NpcFactionSystem _npcFaction = default!;
    [Dependency] private CodeConditionSystem _codeCondition = default!;
    [Dependency] private MetaDataSystem _meta = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private IChatManager _chatManager = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedNinjaGlovesSystem _gloves = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SiliconLawSystem _siliconLaw = default!;
    [Dependency] private IPlayerManager _playerManager = default!;

    private static readonly ProtoId<NpcFactionPrototype> SyndicateFaction = "Syndicate";
    private static readonly ProtoId<NpcFactionPrototype> NanoTrasenFaction = "NanoTrasen";
    private static readonly ProtoId<SiliconLawsetPrototype> NinjaBorgLawsetId = "NinjaBorg";
    private static readonly EntProtoId NinjaBorgChassisPrefab = "BorgChassisNinja";

    private static readonly SoundSpecifier SpyderpatcherSound =
        new SoundPathSpecifier("/Audio/Ambience/Antag/emagged_borg.ogg");

    #region Interaction

    [SubscribeLocalEvent]
    private void OnBeforeInteractHand(Entity<NinjaBorgStealerComponent> stealer, ref BeforeInteractHandEvent args)
    {
        if (args.Handled || !_gloves.AbilityCheck(stealer, args, out var target))
            return;

        if (!TryComp<BorgChassisComponent>(target, out var borgComp))
            return;

        var user = stealer.Owner;
        if (!IsValidTarget((target, borgComp), user))
            return;

        _doAfter.TryStartDoAfter(
            new DoAfterArgs(EntityManager,
            user,
            TimeSpan.FromSeconds(stealer.Comp.Delay),
            new StealBorgDoAfter(),
            target: target,
            used: user,
            eventTarget: user)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = false,
        });

        _popup.PopupEntity(Loc.GetString("ninja-borg-stealing"), target, user);
        args.Handled = true;
    }

    #endregion

    #region DoAfter

    [SubscribeLocalEvent]
    private void OnStealComplete(Entity<NinjaBorgStealerComponent> stealer, ref StealBorgDoAfter args)
    {
        if (args.Cancelled || args.Target is not { } borgId)
            return;

        if (!TryComp<BorgChassisComponent>(borgId, out var borgComp))
            return;

        var user = stealer.Owner;
        if (!IsValidTarget((borgId, borgComp), user))
            return;

        if (!TryComp<SpaceNinjaComponent>(user, out var ninja))
            return;

        var brain = borgComp.BrainEntity;
        if (brain != null)
        {
            var chip = EnsureComp<NinjaBorgBrainChipComponent>(brain.Value);
            chip.NinjaOwner = user;
        }

        var newChassis = ApplyNinjaBorg(borgId, user, borgComp);


        if (newChassis != null
            && _mind.TryGetMind(user, out var mindId, out var mind)
            && _mind.TryFindObjective((mindId, mind), ninja.StealBorgObjective, out var obj))
        {
            _codeCondition.SetCompleted(obj.Value);
        }

        _popup.PopupEntity(Loc.GetString("ninja-borg-steal-success"), newChassis ?? borgId, user);
    }

    #endregion

    #region Chip tracking

    [SubscribeLocalEvent]
    private void OnChipInserted(Entity<NinjaBorgBrainChipComponent> chip, ref EntGotInsertedIntoContainerMessage args)
    {
        var chassis = args.Container.Owner;
        if (!TryComp<BorgChassisComponent>(chassis, out var borgComp))
            return;

        if (args.Container.ID != borgComp.BrainContainerId)
            return;

        if (HasComp<NinjaBorgComponent>(chassis))
            return;

        ApplyNinjaBorg(chassis, chip.Comp.NinjaOwner, borgComp);
    }

    [SubscribeLocalEvent]
    private void OnChipRemoved(Entity<NinjaBorgBrainChipComponent> chip, ref EntGotRemovedFromContainerMessage args)
    {
        var chassis = args.Container.Owner;
        if (!TryComp<BorgChassisComponent>(chassis, out var borgComp))
            return;

        if (args.Container.ID != borgComp.BrainContainerId)
            return;

        RevertNinjaBorg(chassis, chip.Owner);
    }

    #endregion

    #region Conversion

    /// <summary>
    /// Replaces <paramref name="oldChassis"/> with a new BorgChassisNinja entity,
    /// transferring the brain. Returns the new chassis entity, or null on failure.
    /// </summary>
    private EntityUid? ApplyNinjaBorg(EntityUid oldChassis, EntityUid ninja, BorgChassisComponent oldBorgComp)
    {
        if (HasComp<NinjaBorgComponent>(oldChassis))
            return oldChassis;

        var originalPrototype = MetaData(oldChassis).EntityPrototype?.ID ?? string.Empty;
        var originalName = MetaData(oldChassis).EntityName;

        var brain = oldBorgComp.BrainEntity;
        if (brain != null)
        {
            _container.Remove(brain.Value, oldBorgComp.BrainContainer, force: true);
        }

        var coords = Transform(oldChassis).Coordinates;
        var newChassis = SpawnAtPosition(NinjaBorgChassisPrefab, coords);

        if (!TryComp<BorgChassisComponent>(newChassis, out var newBorgComp))
        {
            if (brain != null)
                _container.Insert(brain.Value, oldBorgComp.BrainContainer);
            QueueDel(newChassis);
            return null;
        }

        var ninjaComp = EnsureComp<NinjaBorgComponent>(newChassis);
        ninjaComp.NinjaOwner = ninja;
        ninjaComp.OriginalPrototype = originalPrototype;
        ninjaComp.OriginalName = originalName;
        Dirty(newChassis, ninjaComp);

        _npcFaction.RemoveFaction(newChassis, NanoTrasenFaction, false);
        _npcFaction.AddFaction(newChassis, SyndicateFaction);

        _meta.SetEntityName(newChassis, Loc.GetString("ninja-borg-name"));

        if (brain != null)
        {
            _container.Insert(brain.Value, newBorgComp.BrainContainer);
        }

        QueueDel(oldChassis);
        SetNinjaBorgLaws(newChassis, ninja);

        NotifyBorgPlayer(newChassis);
        _popup.PopupEntity(Loc.GetString("ninja-borg-converted-self"), newChassis, newChassis);

        return newChassis;
    }

    /// <summary>
    /// Sends the SPYDERPATCHER welcome message to the converted borg's player.
    /// </summary>
    private void NotifyBorgPlayer(EntityUid chassis)
    {
        INetChannel? borgChannel = null;
        if (TryComp<ActorComponent>(chassis, out var actor))
        {
            borgChannel = actor.PlayerSession.Channel;
        }
        else if (_mind.TryGetMind(chassis, out _, out var chassisMind)
            && chassisMind.UserId.HasValue && _playerManager.TryGetSessionById(chassisMind.UserId.Value, out var borgSession))
        {
            borgChannel = borgSession.Channel;
        }

        if (borgChannel == null)
            return;

        var msg = Loc.GetString("ninja-borg-spyderpatcher");
        var wrapped = Loc.GetString("chat-manager-server-wrap-message", ("message", msg));
        _chatManager.ChatMessageToOne(ChatChannel.Server, msg, wrapped, default, false,
            borgChannel, colorOverride: Color.LimeGreen);
    }

    #endregion

    #region Revert

    private void RevertNinjaBorg(EntityUid ninjaId, EntityUid brainEntity)
    {
        if (!TryComp<NinjaBorgComponent>(ninjaId, out var ninjaData))
            return;

        RemComp<NinjaBorgComponent>(ninjaId);
        RemComp<NinjaBorgBrainChipComponent>(brainEntity);

        EntityUid? originalChassis = null;
        if (!string.IsNullOrEmpty(ninjaData.OriginalPrototype))
        {
            var coords = Transform(ninjaId).Coordinates;
            originalChassis = SpawnAtPosition(ninjaData.OriginalPrototype, coords);
        }

        if (originalChassis != null && TryComp<BorgChassisComponent>(originalChassis.Value, out var origBorgComp))
        {
            if (!string.IsNullOrEmpty(ninjaData.OriginalName))
            {
                _meta.SetEntityName(originalChassis.Value, ninjaData.OriginalName);
            }

            if (!TerminatingOrDeleted(brainEntity))
            {
                _container.Insert(brainEntity, origBorgComp.BrainContainer);
            }

            _popup.PopupEntity(Loc.GetString("ninja-borg-reverted"), originalChassis.Value, originalChassis.Value);
        }

        RemComp<NinjaBorgChameleonDisguisedComponent>(ninjaId);
        QueueDel(ninjaId);
    }

    #endregion

    #region Laws

    private void SetNinjaBorgLaws(EntityUid uid, EntityUid ninja)
    {
        var lawset = _siliconLaw.GetLawset(NinjaBorgLawsetId);

        // Prepend the zeroth law naming this specific ninja as the Spider Clan master.
        var ninjaName = Name(ninja);
        lawset.Laws.Insert(0,
            new SiliconLaw
        {
            LawString = Loc.GetString("ninja-borg-law-0", ("name", ninjaName)),
            Order = 0
        });

        _siliconLaw.SubvertWithLawset(uid, lawset, SpyderpatcherSound);
    }

    #endregion

    #region Validation

    /// <summary>
    /// Returns true when <paramref name="borg"/> is a valid conversion target for <paramref name="user"/>:
    /// not a xenoborg, not already a ninja borg, not Syndicate-aligned, and the ninja has not
    /// already completed their steal-borg objective or still owns a living converted borg.
    /// </summary>
    private bool IsValidTarget(Entity<BorgChassisComponent> borg, EntityUid user)
    {
        if (HasComp<XenoborgComponent>(borg))
            return false;

        if (HasComp<NinjaBorgComponent>(borg))
            return false;

        if (_npcFaction.IsMember(borg.Owner, SyndicateFaction))
            return false;

        if (TryComp<SpaceNinjaComponent>(user, out var ninja)
            && _mind.TryGetMind(user, out var mindId, out var mind)
            && _mind.TryFindObjective((mindId, mind), ninja.StealBorgObjective, out var obj)
            && _codeCondition.IsCompleted(obj.Value))
        {
            return false;
        }

        var query = EntityQueryEnumerator<NinjaBorgComponent>();
        while (query.MoveNext(out _, out var existing))
        {
            if (existing.NinjaOwner == user)
                return false;
        }

        return true;
    }

    #endregion
}
