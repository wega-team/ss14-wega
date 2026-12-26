using System.Linq;
using Content.Shared.Interaction;
using Content.Shared.Ninja.Components;
using Content.Shared.Popups;
using Content.Shared.Radio;
using Content.Shared.Radio.Components;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;

namespace Content.Server.Ninja.Systems;

/// <summary>
/// Allows the ninja headset to copy encryption channels from other headsets by clicking on them.
/// Keys inside are locked — they cannot be inserted or removed through normal means.
/// </summary>
public sealed partial class NinjaHeadsetSystem : EntitySystem
{
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    private static readonly EntProtoId CopiedKeyProto = "EncryptionKeyNinja";

    #region Channel copying

    [SubscribeLocalEvent]
    private void OnAfterInteract(Entity<NinjaHeadsetComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target == null)
            return;

        if (!TryComp<EncryptionKeyHolderComponent>(args.Target, out var targetHolder))
            return;

        if (!TryComp<EncryptionKeyHolderComponent>(ent.Owner, out var ninjaHolder))
            return;

        args.Handled = true;

        var newChannels = targetHolder.Channels
            .Except(ninjaHolder.Channels)
            .ToHashSet();

        if (newChannels.Count == 0)
        {
            _popup.PopupEntity(Loc.GetString("ninja-headset-no-new-channels"), ent.Owner, args.User);
            return;
        }

        if (ninjaHolder.KeyContainer.ContainedEntities.Count >= ninjaHolder.KeySlots)
        {
            _popup.PopupEntity(Loc.GetString("ninja-headset-key-slots-full"), ent.Owner, args.User);
            return;
        }

        SpawnCopiedKey(ent, ninjaHolder, newChannels);
        _popup.PopupEntity(Loc.GetString("ninja-headset-key-copied"), ent.Owner, args.User);
    }

    /// <summary>
    /// Spawns a new encryption key, fills it with <paramref name="newChannels"/> and inserts
    /// it into the ninja headset's key container.
    /// </summary>
    private void SpawnCopiedKey(
        Entity<NinjaHeadsetComponent> ent,
        EncryptionKeyHolderComponent ninjaHolder,
        HashSet<ProtoId<RadioChannelPrototype>> newChannels)
    {
        var key = SpawnAtPosition(CopiedKeyProto, Transform(ent.Owner).Coordinates);
        Comp<EncryptionKeyComponent>(key).Channels.UnionWith(newChannels);
        _container.Insert(key, ninjaHolder.KeyContainer);
    }

    #endregion
}
