using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Popups;
using Content.Shared.Voucher.Components;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Prototypes;

namespace Content.Shared.Voucher;

public sealed partial class VoucherSystem : EntitySystem
{
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<VoucherComponent, InteractUsingEvent>(OnInteractUsing);

        SubscribeLocalEvent<VoucherCardComponent, UseInHandEvent>(OnCardActivate);
        SubscribeLocalEvent<VoucherCardComponent, VoucherKitSelectedMessage>(OnKitSelected);
    }

    private void OnInteractUsing(Entity<VoucherComponent> entity, ref InteractUsingEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;

        if (!TryComp<VoucherCardComponent>(args.Used, out var cardComp) || cardComp.CurrentKit == null)
        {
            _popup.PopupEntity(Loc.GetString("voucher-need-card"), args.User, args.User);
            return;
        }

        if (!entity.Comp.TypeVoucher.Contains(cardComp.TypeVoucher))
        {
            _popup.PopupEntity(Loc.GetString("voucher-wrong-type"), args.User, args.User);
            return;
        }

        if (!ProtoMan.TryIndex(cardComp.CurrentKit.Value, out var kit))
            return;

        var coords = Transform(entity).Coordinates;
        foreach (var item in kit.Items)
        {
            for (var i = 0; i < item.Amount; i++)
                PredictedSpawnAtPosition(item.Id, coords);
        }

        QueueDel(args.Used);

        _popup.PopupEntity(Loc.GetString("voucher-kit-activated", ("kitName", Loc.GetString(kit.Name))), args.User, args.User);
        _audio.PlayPredicted(entity.Comp.SoundVend, entity, args.User);
    }

    private void OnCardActivate(EntityUid uid, VoucherCardComponent component, UseInHandEvent args)
    {
        if (args.Handled)
            return;

        OpenKitSelectionUI(uid, component, args.User);
        args.Handled = true;
    }

    private void OnKitSelected(EntityUid uid, VoucherCardComponent component, VoucherKitSelectedMessage args)
    {
        component.CurrentKit = args.KitId;
        Dirty(uid, component);
        _popup.PopupEntity(Loc.GetString("voucher-kit-selected", ("kitName", Loc.GetString(ProtoMan.Index(args.KitId).Name))), uid, uid);
    }

    private void OpenKitSelectionUI(EntityUid card, VoucherCardComponent component, EntityUid user)
    {
        var availableKits = new List<ProtoId<VoucherKitPrototype>>();

        foreach (var kitId in component.Kits)
        {
            if (ProtoMan.TryIndex(kitId, out var kit))
                availableKits.Add(kit);
        }

        if (availableKits.Count > 0)
        {
            var state = new VoucherKitSelectionState(availableKits);

            _ui.OpenUi(card, VoucherUiKey.Key, user);
            _ui.SetUiState(card, VoucherUiKey.Key, state);
        }
    }
}
