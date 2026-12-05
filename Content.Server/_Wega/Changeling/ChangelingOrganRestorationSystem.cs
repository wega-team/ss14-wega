using Content.Server.Surgery;
using Content.Shared._Wega.Changeling;
using Content.Shared.Popups;
using Content.Shared.Surgery.Components;

namespace Content.Server._Wega.Changeling;

public sealed partial class ServerChangelingOrganRestorationSystem : EntitySystem
{
    [Dependency] private SurgerySystem _surgery = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    [SubscribeLocalEvent]
    private void OnChangelingOrganRestoration(ChangelingOrganRestorationActionEvent ev)
    {
        if (ev.Handled)
            return;

        if (TryComp<OperatedComponent>(ev.Performer, out var comp))
        {
            _popup.PopupEntity(Loc.GetString("changeling-organ-restoration-doafter"), ev.Performer);
            _surgery.RestoreMissingOrgans((ev.Performer, comp));
            ev.Handled = true;
        }
    }
}
