using System.Linq;
using Content.Shared._Wega.Ninja;
using Content.Shared.Ninja;
using Content.Shared.Ninja.Components;
using Content.Shared.Popups;
using Content.Shared.Station.Components;
using Content.Shared.Warps;
using Robust.Server.GameObjects;
using Robust.Shared.Player;
using Robust.Shared.Random;

namespace Content.Server.Ninja.Systems;

public sealed partial class NinjaTeleConsoleSystem : EntitySystem
{
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    private const float PlayerNearbyRadius = 10f;

    public override void Initialize()
    {
        base.Initialize();
        Subs.BuiEvents<NinjaTeleConsoleComponent>(NinjaTeleConsoleUiKey.Key,
            subs =>
        {
            subs.Event<BoundUIOpenedEvent>(OnUiOpened);
            subs.Event<NinjaTeleConsoleConfirmMessage>(OnConfirm);
        });
    }

    #region BUI

    private void OnUiOpened(Entity<NinjaTeleConsoleComponent> ent, ref BoundUIOpenedEvent args)
    {
        if (!HasComp<SpaceNinjaComponent>(args.Actor))
        {
            _popup.PopupEntity(Loc.GetString("ninja-teleconsole-unauthorized"), args.Actor, args.Actor);
            _ui.CloseUi(ent.Owner, NinjaTeleConsoleUiKey.Key, args.Actor);
            return;
        }

        UpdateUiState(ent);
    }

    private void OnConfirm(Entity<NinjaTeleConsoleComponent> ent, ref NinjaTeleConsoleConfirmMessage args)
    {
        if (!HasComp<SpaceNinjaComponent>(args.Actor))
            return;

        var warp = PickSafeWarp();
        if (warp == null)
        {
            _popup.PopupEntity(Loc.GetString("ninja-teleconsole-no-warp"), args.Actor, args.Actor);
            return;
        }

        _transform.SetCoordinates(args.Actor, Transform(warp.Value).Coordinates);

        _popup.PopupEntity(Loc.GetString("ninja-teleconsole-teleported"), args.Actor, args.Actor, PopupType.LargeCaution);
        _ui.CloseUi(ent.Owner, NinjaTeleConsoleUiKey.Key, args.Actor);
    }

    private void UpdateUiState(Entity<NinjaTeleConsoleComponent> ent)
    {
        var allWarps = GetStationWarps();
        var safeWarps = FilterSafeWarps(allWarps);

        // Warn only if there are no safe warp points at all.
        var noSafeWarp = allWarps.Count > 0 && safeWarps.Count == 0;
        _ui.SetUiState(ent.Owner, NinjaTeleConsoleUiKey.Key, new NinjaTeleConsoleBuiState(noSafeWarp, null));
    }

    #endregion

    #region Warp selection

    /// <summary>
    /// Picks a random warp point with no players within <see cref="PlayerNearbyRadius"/> tiles.
    /// Falls back to any station warp if all are occupied.
    /// </summary>
    private EntityUid? PickSafeWarp()
    {
        var allWarps = GetStationWarps();
        if (allWarps.Count == 0)
            return null;

        var safeWarps = FilterSafeWarps(allWarps);
        return safeWarps.Count > 0
            ? _random.Pick(safeWarps)
            : _random.Pick(allWarps);
    }

    /// <summary>
    /// Returns the subset of <paramref name="warps"/> that have no players nearby.
    /// </summary>
    private List<EntityUid> FilterSafeWarps(List<EntityUid> warps)
    {
        return warps.Where(w => !HasPlayersNearby(w)).ToList();
    }

    private bool HasPlayersNearby(EntityUid warpUid)
    {
        var coords = _transform.GetMapCoordinates(warpUid);
        return _lookup.GetEntitiesInRange<ActorComponent>(coords, PlayerNearbyRadius).Count > 0;
    }

    #endregion

    #region Warps

    /// <summary>
    /// Returns all <see cref="WarpPointComponent"/> entities that lie on a station grid
    /// (excludes Lavaland / off-station warps).
    /// </summary>
    private List<EntityUid> GetStationWarps()
    {
        var stationGrids = GetStationGrids();

        var warps = new List<EntityUid>();
        var warpQuery = EntityQueryEnumerator<WarpPointComponent>();
        while (warpQuery.MoveNext(out var warpUid, out var warp))
        {
            if (warp.Location == null)
                continue;

            var warpGrid = Transform(warpUid).GridUid;
            if (warpGrid == null || !stationGrids.Contains(warpGrid.Value))
                continue;

            warps.Add(warpUid);
        }

        return warps;
    }

    private HashSet<EntityUid> GetStationGrids()
    {
        var stationGrids = new HashSet<EntityUid>();
        var stationQuery = EntityQueryEnumerator<StationDataComponent>();
        while (stationQuery.MoveNext(out _, out var station))
        {
            foreach (var grid in station.Grids)
            {
                stationGrids.Add(grid);
            }
        }

        return stationGrids;
    }

    #endregion
}
