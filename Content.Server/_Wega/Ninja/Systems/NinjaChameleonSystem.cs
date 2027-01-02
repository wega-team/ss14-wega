using Content.Server.Ninja.Components;
using Content.Shared.Speech.EntitySystems;
using Content.Shared.Chat.TypingIndicator;
using Content.Shared.Corvax.TTS;
using Content.Shared.FixedPoint;
using Content.Shared.Access.Components;
using Content.Shared.Access.Systems;
using Content.Shared.Body;
using Content.Shared.Clothing;
using Content.Shared.Clothing.EntitySystems;
using Content.Shared.Damage.Systems;
using Content.Shared.DetailExaminable;
using Content.Shared.DoAfter;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Humanoid;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Components;
using Content.Shared.Inventory;
using Content.Shared.Ninja;
using Content.Shared.Ninja.Components;
using Content.Shared.PDA;
using Content.Shared.Popups;
using Content.Shared.Preferences;
using Content.Shared.Speech;
using Content.Shared.Speech.Components;
using Content.Shared.VoiceMask;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Server.Ninja.Systems;

/// <summary>
/// Manages the Chameleon ninja ability:
/// - gives the ninja a scanner item on demand
/// - scans a target humanoid (2 s) and stores their data on the scanner
/// - self-use of a loaded scanner (3 s) copies name, voice, appearance and examine description
/// - spawns a fragile holographic ID card in the ninja's ID slot
/// - applies a small passive power drain while the module is active
/// - disguise is broken by any incoming damage
/// </summary>
public sealed partial class NinjaChameleonSystem : EntitySystem
{
    [Dependency] private SpaceNinjaSystem _ninja = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private MetaDataSystem _metaData = default!;
    [Dependency] private IdentitySystem _identity = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private HumanoidProfileSystem _humanoidProfile = default!;
    [Dependency] private SharedVisualBodySystem _visualBody = default!;
    [Dependency] private SharedChameleonClothingSystem _chameleonClothing = default!;
    [Dependency] private SharedContainerSystem _containerSystem = default!;
    [Dependency] private VocalSystem _vocal = default!;
    [Dependency] private SharedTypingIndicatorSystem _typingIndicator = default!;
    [Dependency] private SharedJobStatusSystem _jobStatus = default!;
    [Dependency] private SpiderOSSystem _spiderOS = default!;

    private static readonly EntProtoId ScanAlphaRed = "NinjaScanAlphaRed";
    private static readonly EntProtoId ScanAlphaBlue = "NinjaScanAlphaBlue";
    private static readonly EntProtoId ScanAlphaGreen = "NinjaScanAlphaGreen";
    private static readonly EntProtoId ScanBetaRed = "NinjaScanBetaRed";
    private static readonly EntProtoId ScanBetaBlue = "NinjaScanBetaBlue";
    private static readonly EntProtoId ScanBetaGreen = "NinjaScanBetaGreen";

    // Tracks the looping scan effect halves spawned per ninja while they self-scan.
    private readonly Dictionary<EntityUid, (EntityUid Alpha, EntityUid Beta)> _scanEffects = new();

    // Slots whose item we actually repaint to mimic the target. The katana belt / suit storage
    // are excluded so the katana etc. keep their own appearance.
    private const SlotFlags DisguiseSlotMask =
        SlotFlags.OUTERCLOTHING | SlotFlags.INNERCLOTHING | SlotFlags.HEAD | SlotFlags.MASK |
        SlotFlags.EYES | SlotFlags.EARS | SlotFlags.GLOVES | SlotFlags.FEET | SlotFlags.NECK | SlotFlags.BACK;

    // Slots whose on-body visual we hide when the target's matching slot is empty. Wider than
    // the repaint mask: also covers underwear, socks and suit storage (e.g. a gas tank/balloon)
    // so the ninja fully matches a target that isn't wearing those.
    private const SlotFlags HideSlotMask =
        DisguiseSlotMask | SlotFlags.UNDERWEARTOP | SlotFlags.UNDERWEARBOTTOM | SlotFlags.SOCKS | SlotFlags.SUITSTORAGE;

    /// <summary>
    /// Maps a clothing slot flag to the holographic chameleon prototype used to fill an empty
    /// ninja slot so the target's item in that slot can be mimicked.
    /// </summary>
    private static readonly (SlotFlags Flag, EntProtoId Proto)[] ClothingSlotProtos =
    {
        (SlotFlags.INNERCLOTHING, "ClothingUniformJumpsuitChameleon"),
        (SlotFlags.OUTERCLOTHING, "ClothingOuterChameleon"),
        (SlotFlags.HEAD, "ClothingHeadHatChameleon"),
        (SlotFlags.MASK, "ClothingMaskGasChameleon"),
        (SlotFlags.EYES, "ClothingEyesChameleon"),
        (SlotFlags.EARS, "ClothingHeadsetChameleon"),
        (SlotFlags.GLOVES, "ClothingHandsChameleon"),
        (SlotFlags.FEET, "ClothingShoesChameleon"),
        (SlotFlags.NECK, "ClothingNeckChameleon"),
        (SlotFlags.BACK, "ClothingBackpackChameleon"),
    };

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<NinjaChameleonComponent>();
        while (query.MoveNext(out _, out var chameleon))
        {
            if (chameleon.WearerEntity is not { } wearer)
                continue;

            _ninja.TryUseCharge(wearer, chameleon.PassiveDrainRate * frameTime);
        }
    }

    #region Scanner

    [SubscribeLocalEvent]
    private void OnGetScanner(Entity<NinjaChameleonComponent> ent, ref NinjaGetChameleonScannerEvent args)
    {
        if (ent.Comp.ScannerEntity is { } existing && Exists(existing))
        {
            QueueDel(existing);
            return;
        }

        var user = args.Performer;
        if (!_hands.TryGetEmptyHand(user, out _))
        {
            _popup.PopupEntity(Loc.GetString("ninja-hands-full"), user, user);
            return;
        }

        args.Handled = true;

        var scanner = SpawnAtPosition(ent.Comp.ScannerPrototype, Transform(user).Coordinates);
        if (TryComp<ChameleonScannerComponent>(scanner, out var scannerComp))
        {
            scannerComp.SuitEntity = ent.Owner;
            if (ent.Comp.StoredScanTarget is { } stored && Exists(stored))
                scannerComp.ScannedTarget = stored;
        }

        EnsureComp<UnremoveableComponent>(scanner);

        ent.Comp.ScannerEntity = scanner;
        _hands.TryPickupAnyHand(user, scanner);
    }

    [SubscribeLocalEvent]
    private void OnScannerInteract(Entity<ChameleonScannerComponent> scanner, ref AfterInteractEvent args)
    {
        if (args.Handled || args.Target is not { Valid: true } target)
            return;

        if (!TryComp<NinjaChameleonComponent>(scanner.Comp.SuitEntity, out _))
            return;

        if (target == args.User)
        {
            if (!scanner.Comp.HasScannedTarget)
            {
                _popup.PopupEntity(Loc.GetString("chameleon-scanner-no-data"), args.User, args.User);
                return;
            }

            args.Handled = true;

            if (_doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager,
                args.User, scanner.Comp.TransformTime,
                new ChameleonTransformDoAfterEvent(),
                scanner.Owner,
                target: args.User,
                used: scanner.Owner)
            {
                NeedHand = true,
                BreakOnMove = true,
                BreakOnDamage = true,
                Hidden = true,
            }))
            {
                SpawnScanEffect(args.User, scanner.Comp.SuitEntity);
            }

            return;
        }

        if (!HasComp<HumanoidProfileComponent>(target))
            return;

        args.Handled = true;
        StartScanDoAfter(scanner, args.User, target);
    }

    [SubscribeLocalEvent]
    private void OnScanDoAfter(Entity<ChameleonScannerComponent> scanner, ref ChameleonScanDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Target is not { Valid: true } target)
            return;

        args.Handled = true;

        scanner.Comp.ScannedTarget = target;

        // Also persist on the suit so data survives scanner toggles.
        if (TryComp<NinjaChameleonComponent>(scanner.Comp.SuitEntity, out var chameleonComp))
            chameleonComp.StoredScanTarget = target;

        var targetName = Identity.Name(target, EntityManager);
        _popup.PopupEntity(
            Loc.GetString("chameleon-scanner-scan-complete", ("target", targetName)),
            args.User,
            args.User);
    }

    [SubscribeLocalEvent]
    private void OnTransformDoAfter(Entity<ChameleonScannerComponent> scanner, ref ChameleonTransformDoAfterEvent args)
    {
        if (TryComp<NinjaChameleonComponent>(scanner.Comp.SuitEntity, out var ch) && ch.WearerEntity is { } scanNinja)
            ClearScanEffect(scanNinja);

        if (args.Cancelled || args.Handled)
            return;

        var scannedTarget = scanner.Comp.ScannedTarget;
        if (scannedTarget == null || !Exists(scannedTarget.Value))
        {
            _popup.PopupEntity(Loc.GetString("chameleon-scanner-target-gone"), args.User, args.User);
            return;
        }

        var suitUid = scanner.Comp.SuitEntity;
        if (!TryComp<NinjaChameleonComponent>(suitUid, out var chameleon))
            return;

        if (chameleon.WearerEntity is not { } ninja)
            return;

        args.Handled = true;
        if (chameleon.IsDisguised && chameleon.CurrentDisguiseTarget == scannedTarget.Value)
        {
            RemoveDisguise(suitUid, chameleon, ninja);
            _popup.PopupEntity(Loc.GetString("chameleon-disguise-removed"), ninja, ninja);
            return;
        }

        ApplyDisguise(suitUid, chameleon, ninja, scannedTarget.Value);
    }

    private void StartScanDoAfter(Entity<ChameleonScannerComponent> scanner, EntityUid user, EntityUid target)
    {
        _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager,
            user, scanner.Comp.ScanTime,
            new ChameleonScanDoAfterEvent(),
            scanner.Owner,
            target: target,
            used: scanner.Owner)
        {
            NeedHand = true,
            BreakOnMove = true,
            BreakOnDamage = true,
            Hidden = true,
            DistanceThreshold = null,
        });
    }

    [SubscribeLocalEvent]
    private void OnScannerShutdown(Entity<ChameleonScannerComponent> scanner, ref ComponentShutdown args)
    {
        if (!TryComp<NinjaChameleonComponent>(scanner.Comp.SuitEntity, out var chameleon))
            return;

        if (chameleon.ScannerEntity == scanner.Owner)
            chameleon.ScannerEntity = null;
    }

    [SubscribeLocalEvent]
    private void OnFakeIdShutdown(Entity<HolographicNinjaIdCardComponent> id, ref ComponentShutdown args)
    {
        if (!TryComp<NinjaChameleonComponent>(id.Comp.SuitEntity, out var chameleon))
            return;

        if (chameleon.FakeIdCard == id.Owner)
            chameleon.FakeIdCard = null;
    }

    #endregion

    #region Suit

    [SubscribeLocalEvent]
    private void OnSuitEquipped(Entity<NinjaChameleonComponent> ent, ref ClothingGotEquippedEvent args)
    {
        ent.Comp.WearerEntity = args.Wearer;
    }

    [SubscribeLocalEvent]
    private void OnSuitUnequipped(Entity<NinjaChameleonComponent> ent, ref ClothingGotUnequippedEvent args)
    {
        RemoveDisguise(ent.Owner, ent.Comp, args.Wearer);
        ent.Comp.WearerEntity = null;
    }

    #endregion

    #region Disguise

    private void ApplyDisguise(EntityUid suitUid, NinjaChameleonComponent chameleon, EntityUid ninja, EntityUid target)
    {
        CleanupDisguise(suitUid, chameleon, ninja);

        chameleon.OriginalName ??= MetaData(ninja).EntityName;
        chameleon.OriginalDetailExaminable ??= TakeDetailSnapshot(ninja);

        var targetName = MetaData(target).EntityName;

        if (chameleon.OriginalProfile == null && TryComp<HumanoidProfileComponent>(ninja, out var ninjaProfileSnap))
            chameleon.OriginalProfile = BuildSyntheticProfile(ninjaProfileSnap);

        chameleon.OriginalOrganAppearances ??= _visualBody.SaveOrganAppearances(ninja);
        chameleon.OriginalOrganProfiles ??= _visualBody.SaveOrganProfiles(ninja);
        chameleon.OriginalOrganMarkings ??= _visualBody.SaveOrganMarkings(ninja);

        _visualBody.CopyAppearanceFrom(target, ninja);
        _visualBody.CopyOrganProfilesFrom(target, ninja);
        if (TryComp<HumanoidProfileComponent>(target, out var targetProfile))
            _humanoidProfile.ApplyProfileTo(ninja, BuildSyntheticProfile(targetProfile));

        ApplyDetailExaminable(target, ninja);

        var idSlotEmpty = !_inventory.TryGetSlotEntity(ninja, "id", out _);
        var makeFakeId = idSlotEmpty && TargetHasIdCard(target);

        var voiceMask = EnsureComp<VoiceMaskComponent>(suitUid);
        voiceMask.OverrideIdentity = makeFakeId;
        voiceMask.VoiceMaskName = makeFakeId ? targetName : null;
        voiceMask.Active = true;
        voiceMask.AccentHide = false;

        if (TryComp<SpeechComponent>(target, out var tgtSpeech))
            voiceMask.VoiceMaskSpeechVerb = tgtSpeech.SpeechVerb;
        else
            voiceMask.VoiceMaskSpeechVerb = null;

        if (makeFakeId)
        {
            _metaData.SetEntityName(ninja, targetName);
        }

        if (TryComp<SpeechComponent>(target, out var targetSpeech) &&
            TryComp<SpeechComponent>(ninja, out var ninjaSpeech))
        {
            chameleon.OriginalSpeechSounds ??= ninjaSpeech.SpeechSounds;
            ninjaSpeech.SpeechSounds = targetSpeech.SpeechSounds;
            Dirty(ninja, ninjaSpeech);
        }

        if (TryComp<TTSComponent>(target, out var targetTts) &&
            TryComp<TTSComponent>(ninja, out var ninjaTts))
        {
            chameleon.OriginalTTSVoice ??= ninjaTts.VoicePrototypeId;
            ninjaTts.VoicePrototypeId = targetTts.VoicePrototypeId;
            Dirty(ninja, ninjaTts);
        }

        if (TryComp<VocalComponent>(ninja, out var ninjaVocal))
        {
            chameleon.OriginalVocalSounds ??= ninjaVocal.EmoteSounds;
            chameleon.OriginalScreamId ??= ninjaVocal.ScreamId;
        }
        _vocal.CopyComponent(target, ninja);

        if (TryComp<TypingIndicatorComponent>(target, out var targetTyping))
        {
            if (!chameleon.TypingIndicatorOverridden)
            {
                chameleon.OriginalTypingIndicator = TryComp<TypingIndicatorComponent>(ninja, out var ninjaTypingOrig)
                    ? ninjaTypingOrig.TypingIndicatorPrototype
                    : (ProtoId<TypingIndicatorPrototype>?)null;
                chameleon.TypingIndicatorOverridden = true;
            }

            _typingIndicator.SetTypingIndicatorPrototype(ninja, targetTyping.TypingIndicatorPrototype);
        }

        var relay = EnsureComp<ChameleonAccentRelayComponent>(ninja);
        relay.AccentTarget = target;

        _identity.QueueIdentityUpdate(ninja);


        if (makeFakeId)
        {
            SpawnAndEquipFakeId(suitUid, chameleon, ninja, targetName, target);
        }

        ApplyClothingDisguise(suitUid, chameleon, ninja, target);

        var disguiseVisual = EnsureComp<NinjaChameleonVisualComponent>(ninja);
        disguiseVisual.TargetUid = target;
        Dirty(ninja, disguiseVisual);

        chameleon.IsDisguised = true;
        chameleon.CurrentDisguiseTarget = target;
        _popup.PopupEntity(Loc.GetString("chameleon-disguise-applied", ("target", targetName)), ninja, ninja);
    }

    private void RemoveDisguise(EntityUid suitUid, NinjaChameleonComponent chameleon, EntityUid ninja)
    {
        if (!chameleon.IsDisguised)
            return;

        CleanupDisguise(suitUid, chameleon, ninja);
        RemoveClothingDisguise(chameleon, ninja);

        if (TryComp<SpiderOSComponent>(suitUid, out var spiderOs))
            _spiderOS.ApplyStyles(ninja, spiderOs);

        RemCompDeferred<NinjaChameleonVisualComponent>(ninja);

        if (chameleon.OriginalOrganMarkings is { } savedMarkings)
            _visualBody.RestoreOrganMarkings(ninja, savedMarkings);
        if (chameleon.OriginalOrganProfiles is { } savedProfiles)
            _visualBody.RestoreOrganProfiles(savedProfiles);
        if (chameleon.OriginalOrganAppearances is { } savedAppearances)
            _visualBody.RestoreOrganAppearances(savedAppearances);

        chameleon.OriginalOrganMarkings = null;
        chameleon.OriginalOrganProfiles = null;
        chameleon.OriginalOrganAppearances = null;

        if (chameleon.OriginalProfile is { } origProfile)
            _humanoidProfile.ApplyProfileTo(ninja, origProfile);

        chameleon.OriginalProfile = null;

        RestoreNameFallback(ninja, chameleon);
        RestoreDetailExaminable(ninja, chameleon);

        if (TryComp<SpeechComponent>(ninja, out var ninjaSpeech))
        {
            ninjaSpeech.SpeechSounds = chameleon.OriginalSpeechSounds;
            Dirty(ninja, ninjaSpeech);
        }
        chameleon.OriginalSpeechSounds = null;

        if (chameleon.OriginalTTSVoice != null && TryComp<TTSComponent>(ninja, out var ninjaTts))
        {
            ninjaTts.VoicePrototypeId = chameleon.OriginalTTSVoice;
            Dirty(ninja, ninjaTts);
        }
        chameleon.OriginalTTSVoice = null;

        if (chameleon.OriginalScreamId is { } scream && TryComp<VocalComponent>(ninja, out var ninjaVocal))
            _vocal.SetEmoteSounds((ninja, ninjaVocal), chameleon.OriginalVocalSounds, scream);
        chameleon.OriginalVocalSounds = null;
        chameleon.OriginalScreamId = null;

        if (chameleon.TypingIndicatorOverridden && chameleon.OriginalTypingIndicator is { } origTyping)
            _typingIndicator.SetTypingIndicatorPrototype(ninja, origTyping);
        chameleon.OriginalTypingIndicator = null;
        chameleon.TypingIndicatorOverridden = false;

        RemCompDeferred<ChameleonAccentRelayComponent>(ninja);
        RemCompDeferred<VoiceMaskComponent>(suitUid);

        _identity.QueueIdentityUpdate(ninja);
        _jobStatus.UpdateStatus(ninja);

        chameleon.CurrentDisguiseTarget = null;
        chameleon.IsDisguised = false;
    }

    private void RestoreNameFallback(EntityUid ninja, NinjaChameleonComponent chameleon)
    {
        if (chameleon.OriginalName is { } name)
            _metaData.SetEntityName(ninja, name);
    }

    #endregion

     #region Scan effects

    /// <summary>
    /// Spawns the looping holographic self-scan effect, centered on and parented to the ninja, so it
    /// follows them and animates until <see cref="ClearScanEffect"/> removes it. Alpha renders over
    /// the ninja, beta under; colour matches their chosen suit colour.
    /// </summary>
    private void SpawnScanEffect(EntityUid ninja, EntityUid suit)
    {
        ClearScanEffect(ninja);

        var color = TryComp<SpiderOSComponent>(suit, out var spider)
            ? spider.SuitColor
            : NinjaSuitColor.Green;

        var (alphaProto, betaProto) = color switch
        {
            NinjaSuitColor.Red => (ScanAlphaRed, ScanBetaRed),
            NinjaSuitColor.Blue => (ScanAlphaBlue, ScanBetaBlue),
            _ => (ScanAlphaGreen, ScanBetaGreen),
        };

        var coords = new EntityCoordinates(ninja, System.Numerics.Vector2.Zero);
        var alpha = SpawnAtPosition(alphaProto, coords);
        var beta = SpawnAtPosition(betaProto, coords);
        _scanEffects[ninja] = (alpha, beta);
    }

    /// <summary>
    /// Removes the self-scan effect halves once the scan ends (completed or cancelled).
    /// </summary>
    private void ClearScanEffect(EntityUid ninja)
    {
        if (!_scanEffects.Remove(ninja, out var effects))
            return;

        QueueDel(effects.Alpha);
        QueueDel(effects.Beta);
    }

    #endregion

    #region Fake ID

    /// <summary>
    /// Deletes fake PDA, restores original id card from stash, and restores modified clothing visuals.
    /// </summary>
    private void CleanupDisguise(EntityUid suitUid, NinjaChameleonComponent chameleon, EntityUid ninja)
    {
        // Remove the holographic ID without dropping it, then delete it.
        // Strip UnremoveableComponent first so the container forcible-remove succeeds.
        if (chameleon.FakeIdCard is { } fakeId && Exists(fakeId))
        {
            RemComp<UnremoveableComponent>(fakeId);
            if (_containerSystem.TryGetContainingContainer(fakeId, out var fakeContainer))
                _containerSystem.Remove(fakeId, fakeContainer, reparent: false, force: true);

            QueueDel(fakeId);
        }
        chameleon.FakeIdCard = null;

        // Restore the original ID card from the hidden stash.
        if (chameleon.OriginalIdCard is { } origId && Exists(origId))
        {
            if (_containerSystem.TryGetContainingContainer(origId, out var stash))
                _containerSystem.Remove(origId, stash, reparent: false, force: true);

            _inventory.TryEquip(ninja, ninja, origId, "id", silent: true, force: true);
        }
        chameleon.OriginalIdCard = null;
    }

    private void SpawnAndEquipFakeId(EntityUid suitUid, NinjaChameleonComponent chameleon, EntityUid ninja, string targetName, EntityUid target)
    {
        var coords = Transform(ninja).Coordinates;
        var fakePda = SpawnAtPosition(chameleon.FakeIdPrototype, coords);

        var marker = EnsureComp<HolographicNinjaIdCardComponent>(fakePda);
        marker.SuitEntity = suitUid;

        // Find embedded ID in the fake PDA before equipping.
        EntityUid? embeddedId = null;
        if (TryComp<PdaComponent>(fakePda, out var pda))
            embeddedId = pda.ContainedId;

        if (embeddedId == null
            && _containerSystem.TryGetContainer(fakePda, PdaComponent.PdaIdSlotId, out var idContainer)
            && idContainer.ContainedEntities.Count > 0)
            embeddedId = idContainer.ContainedEntities[0];

        // Copy the target's PDA sprite; also copy the embedded ID card sprite and description.
        if (_inventory.TryGetSlotEntity(target, "id", out var targetId) && targetId is { } tId)
        {
            var targetPdaProtoId = MetaData(tId).EntityPrototype?.ID;
            if (targetPdaProtoId != null)
                _chameleonClothing.ForceApplyPrototype(fakePda, targetPdaProtoId, SlotFlags.IDCARD);

            // Find embedded ID card in the target's PDA for sprite and description.
            EntityUid? targetEmbeddedId = null;
            if (TryComp<PdaComponent>(tId, out var targetPdaComp))
                targetEmbeddedId = targetPdaComp.ContainedId;

            if (targetEmbeddedId == null
                && _containerSystem.TryGetContainer(tId, PdaComponent.PdaIdSlotId, out var targetIdCont)
                && targetIdCont.ContainedEntities.Count > 0)
                targetEmbeddedId = targetIdCont.ContainedEntities[0];

            if (targetEmbeddedId is { } targetEid && embeddedId is { } ourEid)
            {
                var targetIdProtoId = MetaData(targetEid).EntityPrototype?.ID;
                if (targetIdProtoId != null)
                {
                    _chameleonClothing.ForceApplyPrototype(ourEid, targetIdProtoId, SlotFlags.IDCARD);
                }

                _metaData.SetEntityDescription(ourEid, MetaData(targetEid).EntityDescription);
            }
        }

        if (embeddedId is { } eid && TryComp<IdCardComponent>(eid, out var embeddedCard))
        {
            embeddedCard.FullName = targetName;
            CopyJobInfoToCard(target, embeddedCard);
            Dirty(eid, embeddedCard);

            EnsureComp<UnremoveableComponent>(eid);
        }

        // Show the target's name as the PDA owner.
        if (TryComp<PdaComponent>(fakePda, out var fakePdaComp))
        {
            fakePdaComp.OwnerName = targetName;
            Dirty(fakePda, fakePdaComp);
        }

        EnsureComp<UnremoveableComponent>(fakePda);

        if (_inventory.TryEquip(ninja, ninja, fakePda, "id", silent: true, force: true))
        {
            chameleon.FakeIdCard = fakePda;
            _jobStatus.UpdateStatus(ninja);
        }
        else
        {
            QueueDel(fakePda);
        }
    }

    /// <summary>
    /// Returns true if the target has an actual ID card — either bare or inside a PDA.
    /// </summary>
    private bool TargetHasIdCard(EntityUid target)
    {
        if (!_inventory.TryGetSlotEntity(target, "id", out var idSlotItem))
            return false;

        var item = idSlotItem.Value;
        if (HasComp<IdCardComponent>(item))
            return true;

        if (TryComp<PdaComponent>(item, out var pda))
        {
            if (pda.ContainedId != null && HasComp<IdCardComponent>(pda.ContainedId))
                return true;

            if (_containerSystem.TryGetContainer(item, PdaComponent.PdaIdSlotId, out var idCont)
                && idCont.ContainedEntities.Count > 0
                && HasComp<IdCardComponent>(idCont.ContainedEntities[0]))
                return true;
        }

        return false;
    }

    private void CopyJobInfoToCard(EntityUid target, IdCardComponent dest)
    {
        if (!_inventory.TryGetSlotEntity(target, "id", out var idSlotItem))
            return;

        var pdaOrCard = idSlotItem.Value;

        IdCardComponent? sourceCard = null;
        if (TryComp<PdaComponent>(pdaOrCard, out var pda))
        {
            EntityUid? embeddedId = pda.ContainedId;
            if (embeddedId == null
                && _containerSystem.TryGetContainer(pdaOrCard, PdaComponent.PdaIdSlotId, out var idCont)
                && idCont.ContainedEntities.Count > 0)
                embeddedId = idCont.ContainedEntities[0];

            if (embeddedId is { } sid)
                TryComp(sid, out sourceCard);
        }
        else
        {
            TryComp(pdaOrCard, out sourceCard);
        }

        if (sourceCard == null)
            return;

        dest.JobTitle = sourceCard.JobTitle;
        dest.LocalizedJobTitle = sourceCard.LocalizedJobTitle;
        dest.JobIcon = sourceCard.JobIcon;
        dest.JobPrototype = sourceCard.JobPrototype;
    }

    #endregion

    #region Clothing disguise

    private static string? GetChameleonProtoForSlot(SlotFlags slotFlags)
    {
        foreach (var (flag, proto) in ClothingSlotProtos)
        {
            if ((slotFlags & flag) != 0)
                return proto;
        }
        return null;
    }

    /// <summary>
    /// Mimics every clothing item the target is wearing. For each of the target's worn slots:
    /// if the ninja already has an item there, override its visuals; otherwise spawn a holographic
    /// chameleon stand-in, equip it, and override its visuals. All changes are reverted later.
    /// </summary>
    private void ApplyClothingDisguise(EntityUid suitUid, NinjaChameleonComponent chameleon, EntityUid ninja, EntityUid target)
    {
        // Save & strip displacement maps for all slots we may touch, so the substituted
        // sprites aren't offset by the original clothing's displacement data.
        if (TryComp<InventoryComponent>(ninja, out var ninjaInventory))
        {
            var ninjaInv = (ninja, ninjaInventory);
            foreach (var slotDef in ninjaInventory.Slots)
            {
                if ((slotDef.SlotFlags & HideSlotMask) == 0)
                    continue;

                var displacements = ninjaInventory.Displacements;
                if (displacements.TryGetValue(slotDef.Name, out var disp)
                    && !chameleon.SavedDisplacements.ContainsKey(slotDef.Name))
                {
                    chameleon.SavedDisplacements[slotDef.Name] = disp;
                    _inventory.RemoveDisplacement(ninjaInv, slotDef.Name);
                }

                var fDisplacements = ninjaInventory.FemaleDisplacements;
                if (fDisplacements.TryGetValue(slotDef.Name, out var femaleDisp)
                    && !chameleon.SavedFemaleDisplacements.ContainsKey(slotDef.Name))
                {
                    chameleon.SavedFemaleDisplacements[slotDef.Name] = femaleDisp;
                    _inventory.RemoveFemaleDisplacement(ninjaInv, slotDef.Name);
                }

                var mDisplacements = ninjaInventory.MaleDisplacements;
                if (mDisplacements.TryGetValue(slotDef.Name, out var maleDisp)
                    && !chameleon.SavedMaleDisplacements.ContainsKey(slotDef.Name))
                {
                    chameleon.SavedMaleDisplacements[slotDef.Name] = maleDisp;
                    _inventory.RemoveMaleDisplacement(ninjaInv, slotDef.Name);
                }
            }
        }

        var ninjaEnum = _inventory.GetSlotEnumerator(ninja, HideSlotMask);
        while (ninjaEnum.MoveNext(out _, out var slotDef))
        {
            // Skip anything outside the hide mask entirely.
            if ((slotDef.SlotFlags & HideSlotMask) == 0)
                continue;

            var targetHasItem = _inventory.TryGetSlotEntity(target, slotDef.Name, out var targetItem);
            var ninjaHasItem = _inventory.TryGetSlotEntity(ninja, slotDef.Name, out var ninjaItem);

            // Target's slot is empty: hide the ninja's own item visual here (without unequipping it,
            // so abilities stay active) so the disguise matches a target who wears nothing in this slot.
            if (!targetHasItem)
            {
                if (ninjaHasItem)
                {
                    EnsureComp<NinjaHiddenClothingComponent>(ninjaItem!.Value);
                    chameleon.HiddenOwnClothing.Add(ninjaItem.Value);
                }
                continue;
            }

            if ((slotDef.SlotFlags & DisguiseSlotMask) == 0)
                continue;

            var targetProtoId = MetaData(targetItem!.Value).EntityPrototype?.ID;
            if (targetProtoId == null)
                continue;

            if (ninjaHasItem)
            {
                _chameleonClothing.ForceApplyPrototype(ninjaItem!.Value, targetProtoId, slotDef.SlotFlags);
                chameleon.DisguisedOwnClothing.Add(ninjaItem.Value);
            }
            else
            {
                var protoForSlot = GetChameleonProtoForSlot(slotDef.SlotFlags);
                if (protoForSlot == null)
                    continue;

                var holo = SpawnAtPosition(protoForSlot, Transform(ninja).Coordinates);
                if (!_inventory.TryEquip(ninja, ninja, holo, slotDef.Name, silent: true, force: true))
                {
                    QueueDel(holo);
                    continue;
                }

                _chameleonClothing.ForceApplyPrototype(holo, targetProtoId, slotDef.SlotFlags);
                EnsureComp<UnremoveableComponent>(holo);
                var marker = EnsureComp<NinjaModifiedClothingComponent>(holo);
                marker.SuitEntity = suitUid;

                chameleon.SpawnedDisguiseClothing.Add(holo);
            }
        }

        // Force the client to re-render worn equipment so newly hidden items disappear.
        if (ninjaInventory != null)
        {
            var ev = new InventoryTemplateUpdated();
            RaiseLocalEvent(ninja, ref ev);
        }
    }

    /// <summary>
    /// Reverts the clothing disguise: deletes spawned holographic items and restores the visuals
    /// of the ninja's own items that were repainted.
    /// </summary>
    private void RemoveClothingDisguise(NinjaChameleonComponent chameleon, EntityUid ninja)
    {
        foreach (var holo in chameleon.SpawnedDisguiseClothing)
        {
            if (!Exists(holo))
                continue;

            RemComp<UnremoveableComponent>(holo);
            if (_containerSystem.TryGetContainingContainer((holo, null), out var container))
                _containerSystem.Remove(holo, container, reparent: false, force: true);

            QueueDel(holo);
        }
        chameleon.SpawnedDisguiseClothing.Clear();

        foreach (var item in chameleon.DisguisedOwnClothing)
        {
            if (!Exists(item))
                continue;

            _chameleonClothing.ForceRemovePrototype(item);
        }
        chameleon.DisguisedOwnClothing.Clear();

        // Un-hide the ninja's own items that were visually suppressed for empty target slots.
        foreach (var item in chameleon.HiddenOwnClothing)
        {
            if (Exists(item))
                RemComp<NinjaHiddenClothingComponent>(item);
        }
        chameleon.HiddenOwnClothing.Clear();

        // Restore displacement maps for slots we touched during disguise.
        if (TryComp<InventoryComponent>(ninja, out var ninjaInventory))
        {
            var ninjaInv = (ninja, ninjaInventory);
            foreach (var (slotName, disp) in chameleon.SavedDisplacements)
                _inventory.SetDisplacement(ninjaInv, slotName, disp);

            foreach (var (slotName, disp) in chameleon.SavedFemaleDisplacements)
                _inventory.SetFemaleDisplacement(ninjaInv, slotName, disp);

            foreach (var (slotName, disp) in chameleon.SavedMaleDisplacements)
                _inventory.SetMaleDisplacement(ninjaInv, slotName, disp);

            chameleon.SavedDisplacements.Clear();
            chameleon.SavedFemaleDisplacements.Clear();
            chameleon.SavedMaleDisplacements.Clear();

            // Re-render worn equipment so restored items become visible again.
            var ev = new InventoryTemplateUpdated();
            RaiseLocalEvent(ninja, ref ev);
        }
    }

    #endregion

    #region Damage reveal

    [SubscribeLocalEvent]
    private void OnNinjaDamaged(Entity<SpaceNinjaComponent> ninja, ref DamageDealtEvent args)
    {
        if (!args.AnyPositive)
            return;

        // Ignore minor environmental/reagent damage (puddles, etc.)
        if (args.Total < FixedPoint2.New(5))
            return;

        if (ninja.Comp.Suit is not { } suitUid)
            return;

        if (!TryComp<NinjaChameleonComponent>(suitUid, out var chameleon) || !chameleon.IsDisguised)
            return;

        RemoveDisguise(suitUid, chameleon, ninja);
    }

    #endregion

    #region Accent relay

    /// <summary>
    /// Runs after all of the ninja's own accent systems so it can replace the message
    /// with what the target would actually say (fully mimicking their accent).
    /// </summary>
    [SubscribeLocalEvent]
    private void OnAccentRelay(Entity<ChameleonAccentRelayComponent> ninja, ref AccentGetEvent args)
    {
        var target = ninja.Comp.AccentTarget;
        if (!Exists(target) || target == ninja.Owner)
            return;

        var targetAccent = new AccentGetEvent(target, args.Message);
        RaiseLocalEvent(target, ref targetAccent, true);
        args.Message = targetAccent.Message;
    }

    #endregion

    #region Detail examinable helpers

    private DetailExaminableSnapshot? TakeDetailSnapshot(EntityUid uid)
    {
        if (!TryComp<DetailExaminableComponent>(uid, out var d))
            return null;

        return new DetailExaminableSnapshot
        {
            Content = d.Content,
            CharContent = d.CharacterContent,
            OOCContent = d.OOCContent,
            TagsContent = d.TagsContent,
            LinksContent = d.LinksContent,
            GreenContent = d.GreenContent,
            YellowContent = d.YellowContent,
            RedContent = d.RedContent,
            NSFWContent = d.NSFWContent,
        };
    }

    private void ApplyDetailExaminable(EntityUid source, EntityUid dest)
    {
        if (!TryComp<DetailExaminableComponent>(source, out var src))
            return;

        var dst = EnsureComp<DetailExaminableComponent>(dest);
        dst.Content = src.Content;
        dst.CharacterContent = src.CharacterContent;
        dst.OOCContent = src.OOCContent;
        dst.TagsContent = src.TagsContent;
        dst.LinksContent = src.LinksContent;
        dst.GreenContent = src.GreenContent;
        dst.YellowContent = src.YellowContent;
        dst.RedContent = src.RedContent;
        dst.NSFWContent = src.NSFWContent;
        Dirty(dest, dst);
    }

    private void RestoreDetailExaminable(EntityUid ninja, NinjaChameleonComponent chameleon)
    {
        if (chameleon.OriginalDetailExaminable == null)
        {
            RemCompDeferred<DetailExaminableComponent>(ninja);
            return;
        }

        var snap = chameleon.OriginalDetailExaminable;
        if (TryComp<DetailExaminableComponent>(ninja, out var d))
        {
            d.Content = snap.Content;
            d.CharacterContent = snap.CharContent;
            d.OOCContent = snap.OOCContent;
            d.TagsContent = snap.TagsContent;
            d.LinksContent = snap.LinksContent;
            d.GreenContent = snap.GreenContent;
            d.YellowContent = snap.YellowContent;
            d.RedContent = snap.RedContent;
            d.NSFWContent = snap.NSFWContent;
            Dirty(ninja, d);
        }
    }

    #endregion

    #region Helpers

    private static HumanoidCharacterProfile BuildSyntheticProfile(HumanoidProfileComponent target)
    {
        return new HumanoidCharacterProfile()
            .WithSpecies(target.Species)
            .WithSex(target.Sex)
            .WithGender(target.Gender)
            .WithAge(target.Age)
            .WithVoice(target.Voice)
            .WithBarkVoice(target.BarkVoice)
            .WithStatus(target.Status)
            .WithHeight(target.Height);
    }

    #endregion
}
