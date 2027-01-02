using Content.Server.Chat.Managers;
using Content.Server.Ninja.Components;
using Content.Server.Silicons.Laws;
using Content.Shared.Chat;
using Content.Shared.DoAfter;
using Content.Shared.Interaction;
using Content.Shared.Ninja.Components;
using Content.Shared.Popups;
using Content.Shared.Silicons.Laws;
using Content.Shared.Silicons.Laws.Components;
using Content.Shared.Silicons.StationAi;
using Robust.Shared.Player;

namespace Content.Server.Ninja.Systems;

public sealed partial class AiLawHackerSystem : EntitySystem
{
    [Dependency] private IChatManager _chat = default!;
    [Dependency] private IonLawSystem _ionLaw = default!;
    [Dependency] private NinjaGlovesSystem _gloves = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SiliconLawSystem _siliconLaw = default!;

    [SubscribeLocalEvent(after: [typeof(SiliconLawSystem)])]
    private void OnAiAppeared(Entity<StationAiHeldComponent> ent, ref MapInitEvent args)
    {
        var query = EntityQueryEnumerator<NinjaHackedAiComponent>();
        while (query.MoveNext(out _, out var hacked))
        {
            if (hacked.Lawset == null)
                continue;

            _siliconLaw.SubvertWithLawset(ent.Owner, hacked.Lawset.Clone());
            return;
        }
    }

    [SubscribeLocalEvent]
    private void OnBeforeInteractHand(EntityUid uid, AiLawHackerComponent comp, BeforeInteractHandEvent args)
    {
        if (args.Handled || !TryComp<SiliconLawUpdaterComponent>(args.Target, out var updater))
            return;

        if (!_gloves.AbilityCheck(uid, args, out var target))
            return;

        var doAfterArgs = new DoAfterArgs(EntityManager, uid, comp.Delay, new AiLawHackDoAfterEvent(), target: target, used: uid, eventTarget: uid)
        {
            BreakOnDamage = true,
            BreakOnMove = true,
            MovementThreshold = 0.5f,
            CancelDuplicate = false
        };

        _doAfter.TryStartDoAfter(doAfterArgs);
        _popup.PopupEntity(Loc.GetString("ninja-ai-hack-start"), uid, uid);

        // Alert every AI that the console targets.
        NotifyAiEntities(updater, "ninja-ai-hack-alert");

        args.Handled = true;
    }

    [SubscribeLocalEvent]
    private void OnDoAfter(EntityUid uid, AiLawHackerComponent comp, AiLawHackDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Target == null)
            return;

        if (!TryComp<SiliconLawUpdaterComponent>(args.Target.Value, out var updater))
            return;

        var newLawset = BuildIonLawset(comp.IonLawCount);

        // Apply to every AI entity the console currently targets.
        var query = EntityManager.CompRegistryQueryEnumerator(updater.Components);
        while (query.MoveNext(out var ai))
            _siliconLaw.SubvertWithLawset(ai, newLawset.Clone());

        EnsureComp<NinjaHackedAiComponent>(args.Target.Value).Lawset = newLawset;
        _popup.PopupEntity(Loc.GetString("ninja-ai-hack-success"), uid, uid);

        RemComp<AiLawHackerComponent>(uid);
        var ev = new AiLawsHackedEvent(uid, args.Target.Value);
        RaiseLocalEvent(uid, ref ev);
    }

    /// <summary>
    /// Builds a lawset consisting of <paramref name="count"/> freshly rolled ion laws.
    /// </summary>
    private SiliconLawset BuildIonLawset(int count)
    {
        var lawset = new SiliconLawset { ObeysTo = string.Empty };
        for (var i = 0; i < count; i++)
        {
            lawset.Laws.Add(new SiliconLaw
            {
                Order = i + 1,
                LawString = _ionLaw.GetIonLaw(),
                LawIdentifierOverride = (i + 1).ToString()
            });
        }

        return lawset;
    }

    private void NotifyAiEntities(SiliconLawUpdaterComponent updater, string locKey)
    {
        // Both Loc calls produce identical strings for every AI, so hoist them out of the loop.
        var msg = Loc.GetString(locKey);
        var wrapped = Loc.GetString("chat-manager-server-wrap-message", ("message", msg));

        var query = EntityManager.CompRegistryQueryEnumerator(updater.Components);
        while (query.MoveNext(out var ai))
        {
            if (!TryComp<ActorComponent>(ai, out var actor))
                continue;

            _chat.ChatMessageToOne(ChatChannel.Server, msg, wrapped, default, false, actor.PlayerSession.Channel, colorOverride: Color.Red);
        }
    }
}

/// <summary>
/// Raised on the ninja when AI laws have been successfully replaced.
/// </summary>
[ByRefEvent]
public record struct AiLawsHackedEvent(EntityUid Used, EntityUid Target);
