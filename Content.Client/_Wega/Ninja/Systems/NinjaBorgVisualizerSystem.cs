using Content.Client.Silicons.Borgs;
using Content.Shared.Ninja.Components;
using Content.Shared.Silicons.Borgs.Components;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Utility;

namespace Content.Client._Wega.Ninja.Systems;

/// <summary>
/// Swaps a borg chassis between its original skin, the ninja skin, and the service-borg disguise skin.
/// </summary>
public sealed partial class NinjaBorgVisualizerSystem : EntitySystem
{
    [Dependency] private BorgSystem _borgSystem = default!;
    [Dependency] private SpriteSystem _sprite = default!;

    private static readonly ResPath NinjaRsi = new("_Wega/Mobs/Silicon/Chassis/ninja.rsi");
    private static readonly ResPath ChassisRsi = new("Mobs/Silicon/Chassis/service.rsi");

    // Cached original Body/Light layer states + borg mind states, keyed by entity.
    // Shared between ninja and chameleon disguise — they are always mutually exclusive.
    private readonly Dictionary<EntityUid, CachedSkin> _cache = new();

    private readonly record struct CachedSkin(
        RSI.StateId Body,
        RSI.StateId Light,
        string HasMind,
        string NoMind);

    #region Skin application

    [SubscribeLocalEvent]
    private void OnNinjaStartup(EntityUid uid, NinjaBorgVisualsComponent _, ComponentStartup args)
        => ApplySkin(uid, NinjaRsi, "ninja", "ninja_e", "ninja_e", "ninja_e");

    [SubscribeLocalEvent]
    private void OnDisguisedStartup(EntityUid uid, NinjaBorgChameleonDisguisedComponent _, ComponentStartup args)
        => ApplySkin(uid, ChassisRsi, "service", "service_e", "service_e", "service_e_r");

    private void ApplySkin(
        EntityUid uid,
        ResPath rsi,
        string bodyState,
        string lightState,
        string hasMindState,
        string noMindState)
    {
        if (!TryComp<SpriteComponent>(uid, out var sprite))
            return;

        CacheIfNeeded(uid, sprite);

        if (TryComp<BorgChassisComponent>(uid, out var borg))
            _borgSystem.SetMindStates((uid, borg), hasMindState, noMindState);

        _sprite.LayerSetRsi((uid, sprite), BorgVisualLayers.Body, rsi, bodyState);
        _sprite.LayerSetRsi((uid, sprite), BorgVisualLayers.Light, rsi, lightState);
        _sprite.LayerSetVisible((uid, sprite), BorgVisualLayers.Light, true);
    }

    #endregion

    #region Restore

    [SubscribeLocalEvent]
    private void OnNinjaRemoved(EntityUid uid, NinjaBorgVisualsComponent _, ComponentRemove args)
        => RestoreFromCache(uid);

    [SubscribeLocalEvent]
    private void OnDisguisedRemoved(EntityUid uid, NinjaBorgChameleonDisguisedComponent _, ComponentRemove args)
        => RestoreFromCache(uid);

    private void RestoreFromCache(EntityUid uid)
    {
        if (!_cache.Remove(uid, out var saved))
            return;

        if (TerminatingOrDeleted(uid))
            return;

        if (!TryComp<SpriteComponent>(uid, out var sprite))
            return;

        _sprite.LayerSetRsi((uid, sprite), BorgVisualLayers.Body, null, saved.Body);
        _sprite.LayerSetRsi((uid, sprite), BorgVisualLayers.Light, null, saved.Light);

        if (TryComp<BorgChassisComponent>(uid, out var borg))
            _borgSystem.SetMindStates((uid, borg), saved.HasMind, saved.NoMind);
    }

    #endregion

    #region Cache

    private void CacheIfNeeded(EntityUid uid, SpriteComponent sprite)
    {
        if (_cache.ContainsKey(uid))
            return;

        if (!_sprite.LayerMapTryGet((uid, sprite), BorgVisualLayers.Body, out var bodyIdx, false) ||
            !_sprite.LayerMapTryGet((uid, sprite), BorgVisualLayers.Light, out var lightIdx, false))
            return;

        var hasMind = string.Empty;
        var noMind = string.Empty;
        if (TryComp<BorgChassisComponent>(uid, out var borg))
        {
            hasMind = borg.HasMindState;
            noMind = borg.NoMindState;
        }

        _cache[uid] = new CachedSkin(
            _sprite.LayerGetRsiState((uid, sprite), bodyIdx),
            _sprite.LayerGetRsiState((uid, sprite), lightIdx),
            hasMind,
            noMind);
    }

    #endregion
}
