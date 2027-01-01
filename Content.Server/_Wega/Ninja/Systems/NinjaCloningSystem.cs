using System.Linq;
using Content.Server._Wega.AutoDust;
using Content.Server.Ghost;
using Content.Server.Ninja.Components;
using Content.Server.Preferences.Managers;
using Content.Shared._Wega.AutoDust;
using Content.Shared.Administration;
using Content.Shared.Body;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Interaction.Components;
using Content.Shared.Inventory;
using Content.Shared.Mind;
using Content.Shared.Mobs;
using Content.Shared.Ninja;
using Content.Shared.NPC.Components;
using Content.Shared.NPC.Systems;
using Content.Shared.Ninja.Components;
using Content.Shared.NPC.Prototypes;
using Content.Shared.Preferences;
using Content.Shared.Roles;
using Content.Shared.Station.Systems;
using Robust.Server.Containers;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server.Ninja.Systems;

/// <summary>
/// Handles the "Second Chance / Cloning" ability for space ninjas.
/// On death: spawn a clone, immediately transfer the player's mind to it, lock it inside the
/// bound NinjaCloningCapsule structure for 30 seconds, then eject it.
/// </summary>
public sealed partial class NinjaCloningSystem : EntitySystem
{
    [Dependency] private ContainerSystem _container = default!;
    [Dependency] private HumanoidProfileSystem _humanoidProfile = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IServerPreferencesManager _prefs = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private MetaDataSystem _metaData = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private NinjaSuitSystem _ninjaSuit = default!;
    [Dependency] private NpcFactionSystem _factions = default!;
    [Dependency] private StationSpawningSystem _spawning = default!;
    [Dependency] private SharedVisualBodySystem _visualBody = default!;
    [Dependency] private SpiderOSSystem _spiderOS = default!;

    private static readonly ProtoId<NpcFactionPrototype> SyndicateFaction = "Syndicate";
    private static readonly ProtoId<StartingGearPrototype> RespawnGear = "SpaceNinjaGearRespawn";

    /// <summary>
    /// Equipment slots whose items are locked (unremoveable) on the clone.
    /// </summary>
    private static readonly string[] NinjaSlots =
    [
        "outerClothing",
        "mask",
        "head",
        "gloves",
        "shoes",
    ];

    private const string CapsuleBodyContainerId = "ninja-cloning-body";
    private const string OuterClothingSlot = "outerClothing";

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<NinjaCloningComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (!comp.InCapsule || _timing.CurTime < comp.RespawnAt)
                continue;

            EjectFromCapsule((uid, comp));
        }
    }

    [SubscribeLocalEvent]
    private void OnCapsuleInit(Entity<NinjaCloningCapsuleComponent> ent, ref ComponentInit args)
    {
        ent.Comp.BodyContainer = _container.EnsureContainer<ContainerSlot>(ent.Owner, CapsuleBodyContainerId);
    }

    #region Capsule binding

    /// <summary>
    /// Binds the nearest unclaimed capsule on the same map to the ninja.
    /// Called from <see cref="NinjaSuitSystem"/> when the Cloning ability is chosen.
    /// </summary>
    public void BindCapsule(EntityUid user, NinjaCloningComponent comp)
    {
        var userMap = Transform(user).MapID;
        var query = EntityQueryEnumerator<NinjaCloningCapsuleComponent>();
        while (query.MoveNext(out var capsuleUid, out var capsuleComp))
        {
            if (Transform(capsuleUid).MapID != userMap)
                continue;

            if (capsuleComp.BoundNinja != null)
                continue;

            comp.CapsuleEntity = capsuleUid;
            capsuleComp.BoundNinja = user;
            _appearance.SetData(capsuleUid, NinjaCloningCapsuleVisuals.Active, true);
            break;
        }
    }

    #endregion

    #region Trigger

    [SubscribeLocalEvent(before: [typeof(AutoDustSystem)])]
    private void OnMobStateChanged(Entity<NinjaCloningComponent> ent, ref MobStateChangedEvent args)
    {
        if (ent.Comp.Used)
            return;

        var shouldClone = args.NewMobState == MobState.Dead;

        // When OnCrit auto-dust is active the body will be dusted at Critical,
        // so trigger cloning immediately at that point instead of waiting for Dead.
        if (!shouldClone && args.NewMobState == MobState.Critical
            && TryComp<AutoDustComponent>(ent.Owner, out var dust)
            && dust.Trigger == AutoDustTrigger.OnCrit)
        {
            shouldClone = true;
        }

        if (!shouldClone)
            return;

        StartCloning(ent);
    }

    [SubscribeLocalEvent]
    private void OnGhostAttemptHandle(GhostAttemptHandleEvent args)
    {
        if (args.Handled)
            return;

        if (args.Mind.OwnedEntity is not { } body)
            return;

        if (!TryComp<NinjaCloningComponent>(body, out var cloning) || cloning.Used)
            return;

        if (cloning.CapsuleEntity == null || !Exists(cloning.CapsuleEntity.Value))
            return;

        StartCloning((body, cloning));

        args.Handled = true;
        args.Result = false;
    }

    #endregion

    #region Cloning

    private void StartCloning(Entity<NinjaCloningComponent> ent)
    {
        var (uid, comp) = ent;
        comp.Used = true;

        var savedDustTrigger = TryComp<AutoDustComponent>(uid, out var origDust)
            ? origDust.Trigger
            : AutoDustTrigger.OnDeath;

        if (!_mind.TryGetMind(uid, out var mindId, out var mindComp))
        {
            ResetCapsuleAppearance(comp);
            return;
        }

        if (comp.CapsuleEntity == null || !TryComp<NinjaCloningCapsuleComponent>(comp.CapsuleEntity.Value, out var capsuleComp))
            return;

        var capsuleUid = comp.CapsuleEntity.Value;
        var spawnCoords = Transform(capsuleUid).Coordinates;

        var profile = ResolveProfile(mindComp, out var species);
        var newEntity = SpawnClone(uid, profile, species, spawnCoords);

        EquipClone(newEntity, comp);

        var cloneDust = EnsureComp<AutoDustComponent>(newEntity);
        cloneDust.Trigger = savedDustTrigger;

        var cloneComp = EnsureComp<NinjaCloningComponent>(newEntity);
        cloneComp.Used = true;
        cloneComp.InCapsule = true;
        cloneComp.RespawnAt = _timing.CurTime + NinjaCloningComponent.CapsuleDuration;
        cloneComp.CapsuleEntity = capsuleUid;
        Dirty(newEntity, cloneComp);

        _mind.TransferTo(mindId, newEntity, true, false, mindComp);
        _container.Insert(newEntity, capsuleComp.BodyContainer);
        EnsureComp<AdminFrozenComponent>(newEntity);
    }

    /// <summary>
    /// Resolves the player's humanoid profile and species prototype for spawning,
    /// falling back to a random profile if prefs are unavailable.
    /// </summary>
    private HumanoidCharacterProfile ResolveProfile(MindComponent mindComp, out SpeciesPrototype species)
    {
        var profile = mindComp.UserId is { } userId
            ? _prefs.GetPreferences(userId).SelectedCharacter
            : null;

        profile ??= HumanoidCharacterProfile.RandomWithSpecies();
        species = _proto.TryIndex(profile.Species, out var found)
            ? found
            : _proto.Index(HumanoidCharacterProfile.DefaultSpecies);

        return profile.WithSpecies(species.ID);
    }

    private EntityUid SpawnClone(
        EntityUid uid,
        HumanoidCharacterProfile profile,
        SpeciesPrototype species,
        EntityCoordinates coords)
    {
        var newEntity = SpawnAtPosition(species.Prototype, coords);

        _visualBody.ApplyProfileTo(newEntity, profile);
        _humanoidProfile.ApplyProfileTo(newEntity, profile);
        _metaData.SetEntityName(newEntity, Name(uid));

        EnsureComp<SpaceNinjaComponent>(newEntity);
        if (TryComp<NpcFactionMemberComponent>(newEntity, out var factionComp))
        {
            foreach (var faction in factionComp.Factions.ToList())
                _factions.RemoveFaction(newEntity, faction);
        }

        _factions.AddFaction(newEntity, SyndicateFaction);
        _spawning.EquipStartingGear(newEntity, RespawnGear);

        return newEntity;
    }

    /// <summary>
    /// Applies saved SpiderOS settings, granted abilities, and unremoveable flags
    /// to the freshly spawned clone.
    /// </summary>
    private void EquipClone(EntityUid newEntity, NinjaCloningComponent comp)
    {
        if (!_inventory.TryGetSlotEntity(newEntity, OuterClothingSlot, out var suitUid)
            || !TryComp<SpiderOSComponent>(suitUid, out var spiderOS))
            return;

        spiderOS.SuitColor = comp.SavedSuitColor;
        spiderOS.SuitGender = comp.SavedSuitGender;
        spiderOS.SuitStyleVariant = comp.SavedSuitStyleVariant;
        spiderOS.AbilityChoices = (NinjaAbilityChoice[])comp.SavedChoices.Clone();
        spiderOS.IsActivated = true;
        Dirty(suitUid.Value, spiderOS);

        _spiderOS.ApplyStyles(newEntity, spiderOS);
        _ninjaSuit.GrantChosenAbilities(suitUid.Value, newEntity, comp.SavedChoices);

        foreach (var slot in NinjaSlots)
        {
            if (_inventory.TryGetSlotEntity(newEntity, slot, out var item))
                EnsureComp<UnremoveableComponent>(item.Value);
        }
    }

    #endregion

    #region Capsule eject

    private void EjectFromCapsule(Entity<NinjaCloningComponent> ent)
    {
        var (uid, comp) = ent;
        comp.InCapsule = false;
        Dirty(uid, comp);

        RemComp<AdminFrozenComponent>(uid);
        _container.TryRemoveFromContainer(uid);

        ResetCapsuleAppearance(comp);
    }

    private void ResetCapsuleAppearance(NinjaCloningComponent comp)
    {
        if (comp.CapsuleEntity == null || !TryComp<NinjaCloningCapsuleComponent>(comp.CapsuleEntity.Value, out var capsuleComp))
            return;

        capsuleComp.BoundNinja = null;
        _appearance.SetData(comp.CapsuleEntity.Value, NinjaCloningCapsuleVisuals.Active, false);
    }

    #endregion
}
