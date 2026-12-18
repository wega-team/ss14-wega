using Content.Shared.Actions;
using Content.Shared.Body;
using Content.Shared.Changeling.Components;
using Content.Shared.Popups;
using Content.Shared.Surgery.Components;
using Robust.Shared.Audio.Systems;

namespace Content.Shared._Wega.Changeling;

public abstract partial class ChangelingOrganRegenerationSystem : EntitySystem
{
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedVisualBodySystem _visualBody = default!;

    [SubscribeLocalEvent]
    private void OnChangelingOrganRegeneration(Entity<ChangelingOrganRegenerationComponent> ent, ref ChangelingOrganRegenerationActionEvent args)
    {
        if (args.Handled)
            return;

        if (TryComp<OperatedComponent>(args.Performer, out var comp))
        {
            _audio.PlayPvs(ent.Comp.ActivatedSound, args.Performer);
            _popup.PopupEntity(Loc.GetString(ent.Comp.ActivatedPopup, ("user", args.Performer)), args.Performer, args.Performer, PopupType.Medium);
            RegenerateOrgans(args.Performer, comp);

            if (TryComp<ChangelingIdentityComponent>(args.Performer, out var identity) && identity.CurrentIdentity != null)
            {
                _visualBody.CopyAppearanceFrom(identity.CurrentIdentity.Value, args.Performer);
            }

            args.Handled = true;
        }
    }

    protected virtual void RegenerateOrgans(EntityUid uid, OperatedComponent comp) { }
}

public sealed partial class ChangelingOrganRegenerationActionEvent : InstantActionEvent;
