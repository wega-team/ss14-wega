using System.Linq;
using System.Numerics;
using Content.Shared.Database;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Body;
using Robust.Server.GameObjects;
using Content.Shared.Prosthesis;

namespace Content.Server.Prosthesis;

public sealed partial class ProsthesisSystem : EntitySystem
{
    [Dependency] private UserInterfaceSystem _uiSystem = default!;
    [Dependency] private SharedVisualBodySystem _visualBody = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ProsthesisComponent, ProsthesisColorMessage>(OnProsthesisBoundUIColor);
        SubscribeLocalEvent<ProsthesisComponent, UseInHandEvent>(OnProsthesisUse);
        SubscribeLocalEvent<ProsthesisComponent, OrganGotInsertedEvent>(OnGotInserted);
        SubscribeLocalEvent<ProsthesisComponent, ProsthesisSynchronizationMessage>(OnSetSynchronization);
    }


    private void OnProsthesisUse(EntityUid uid, ProsthesisComponent component, UseInHandEvent args)
    {
        if (args.Handled)
            return;

        if (!_uiSystem.HasUi(uid, ProsthesisUiKey.Key))
            return;

        _uiSystem.TryToggleUi(uid, ProsthesisUiKey.Key, args.User);
        _uiSystem.SetUiState(uid, ProsthesisUiKey.Key, new ProsthesisBoundUserInterfaceState(component.Color, component.Synchronization));
        args.Handled = true;
    }

    private void OnProsthesisBoundUIColor(EntityUid uid, ProsthesisComponent comp, ProsthesisColorMessage args)
    {
        comp.Color = args.Color.WithAlpha(MathF.Max(args.Color.A, 0.55f));
        Dirty(uid, comp);
    }

    private void OnSetSynchronization(Entity<ProsthesisComponent> ent, ref ProsthesisSynchronizationMessage args)
    {
        ent.Comp.Synchronization = args.Synchronization;
        Dirty(ent);
    }

    private void OnGotInserted(Entity<ProsthesisComponent> ent, ref OrganGotInsertedEvent args)
    {
        var uid = ent.Owner;

        if (!TryComp<VisualOrganComponent>(uid, out var organ))
            return;

        if (!TryComp<BodyComponent>(args.Target, out var body))
            return;

        var profile = organ.Profile;
        profile.SkinColor = ent.Comp.Color;
        var applyEv = new ApplyOrganProfileDataEvent(profile, null);
        var relayedEv = new BodyRelayedEvent<ApplyOrganProfileDataEvent>((args.Target, body), applyEv);

        _visualBody.SyncOrganVisual((uid, organ), args.Target, ent.Comp.Synchronization);
        RaiseLocalEvent(uid, ref relayedEv);
    }
}