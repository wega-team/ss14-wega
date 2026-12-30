using Content.Shared.Body;
using Content.Shared.Chat.Prototypes;
using Content.Shared.Chat.TypingIndicator;
using Content.Shared.DisplacementMap;
using Content.Shared.Inventory;
using Content.Shared.Preferences;
using Content.Shared.Speech;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.Ninja.Components;

/// <summary>
/// Placed on the ninja suit when the Chameleon ability is chosen.
/// Tracks disguise state, the spawned holographic ID card, and all original state
/// captured for restoration when the disguise is removed.
/// </summary>
[RegisterComponent]
public sealed partial class NinjaChameleonComponent : Component
{
    /// <summary>
    /// Whether a disguise is currently applied.
    /// </summary>
    [DataField]
    public bool IsDisguised;

    /// <summary>
    /// The entity the current disguise is mimicking, if any. Null while not disguised.
    /// Used to detect "re-scan on self while already disguised as this target" and toggle
    /// the disguise off instead of reapplying it.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public EntityUid? CurrentDisguiseTarget;

    /// <summary>
    /// Tracks the entity currently wearing the suit.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public EntityUid? WearerEntity;

    /// <summary>
    /// Last successfully scanned humanoid. Persists across scanner toggles so the ninja
    /// can re-disguise without rescanning.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public EntityUid? StoredScanTarget;

    /// <summary>
    /// Reference to the spawned holographic ID card (if any).
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public EntityUid? FakeIdCard;

    /// <summary>
    /// The original item that was in the ninja's id slot before the holo PDA was inserted.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public EntityUid? OriginalIdCard;

    /// <summary>
    /// Prototype of the holographic ID card spawned on disguise.
    /// </summary>
    [DataField]
    public EntProtoId FakeIdPrototype = "HolographicNinjaIdCard";

    /// <summary>
    /// The scanner item currently held by the ninja, if any. Prevents spawning duplicates.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public EntityUid? ScannerEntity;

    /// <summary>
    /// Prototype of the chameleon scanner spawned by the toggle action.
    /// </summary>
    [DataField]
    public EntProtoId ScannerPrototype = "NinjaChameleonScanner";

    /// <summary>
    /// Prototype of the toggle action that spawns/despawns the scanner.
    /// </summary>
    [DataField]
    public EntProtoId ChameleonScannerAction = "ActionNinjaGetChameleonScanner";

    /// <summary>
    /// Passive charge drain per second while this module is active.
    /// </summary>
    [DataField]
    public float PassiveDrainRate = 0.2f;

    /// <summary>
    /// Ninja's original entity name, captured on first disguise.
    /// </summary>
    [DataField]
    public string? OriginalName;

    /// <summary>
    /// Snapshot of the ninja's DetailExaminableComponent before first disguise.
    /// Null if they had none.
    /// </summary>
    [DataField]
    public DetailExaminableSnapshot? OriginalDetailExaminable;

    /// <summary>
    /// Snapshot of the ninja's humanoid profile (species, age, sex, height) before first disguise.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public HumanoidCharacterProfile? OriginalProfile;

    /// <summary>
    /// Ninja's original speech sounds.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public ProtoId<SpeechSoundsPrototype>? OriginalSpeechSounds;

    /// <summary>
    /// Ninja's original TTS voice id.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public string? OriginalTTSVoice;

    /// <summary>
    /// Ninja's original emote sounds.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public ProtoId<EmoteSoundsPrototype>? OriginalVocalSounds;

    /// <summary>
    /// Ninja's original scream emote id.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public ProtoId<EmotePrototype>? OriginalScreamId;

    /// <summary>
    /// Ninja's original typing indicator prototype (the typing bubble).
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public ProtoId<TypingIndicatorPrototype>? OriginalTypingIndicator;

    /// <summary>
    /// Whether a typing indicator override is currently applied.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public bool TypingIndicatorOverridden;

    /// <summary>
    /// Per-organ sprite (RSI) data captured before the first disguise.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public Dictionary<EntityUid, OrganAppearanceSnapshot>? OriginalOrganAppearances;

    /// <summary>
    /// Per-organ profile (skin/eye colour, sex) captured before the first disguise.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public Dictionary<EntityUid, OrganProfileData>? OriginalOrganProfiles;

    /// <summary>
    /// Per-organ markings captured before the first disguise.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public Dictionary<EntityUid, OrganMarkingSnapshot>? OriginalOrganMarkings;

    /// <summary>
    /// Holographic clothing items spawned into the ninja's empty slots to mimic the target's
    /// outfit. Removed and deleted on revert.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public List<EntityUid> SpawnedDisguiseClothing = new();

    /// <summary>
    /// The ninja's own pre-existing worn items whose visuals were overridden via the chameleon
    /// system to look like the target's items. Restored to their real visuals on revert.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public List<EntityUid> DisguisedOwnClothing = new();

    /// <summary>
    /// The ninja's own worn items whose on-body visual was hidden (target's slot was empty).
    /// The items stay equipped (abilities preserved); their visuals are restored on revert.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public List<EntityUid> HiddenOwnClothing = new();

    /// <summary>
    /// Saves the original displacement data for slots touched by the chameleon disguise,
    /// so it can be restored when the disguise is removed.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public Dictionary<string, DisplacementData> SavedDisplacements = new();

    [ViewVariables(VVAccess.ReadOnly)]
    public Dictionary<string, DisplacementData> SavedFemaleDisplacements = new();

    [ViewVariables(VVAccess.ReadOnly)]
    public Dictionary<string, DisplacementData> SavedMaleDisplacements = new();
}

/// <summary>
/// Marker placed on the holographic ID card so it knows which suit to notify when destroyed.
/// </summary>
[RegisterComponent]
public sealed partial class HolographicNinjaIdCardComponent : Component
{
    /// <summary>
    /// The suit entity that spawned this holographic ID card.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public EntityUid SuitEntity;
}

/// <summary>
/// Placed on a ninja's clothing item whose visuals were overridden by the Chameleon disguise.
/// When the item is unequipped by the ninja, the disguise is removed.
/// </summary>
[RegisterComponent]
public sealed partial class NinjaModifiedClothingComponent : Component
{
    /// <summary>
    /// The ninja suit entity that manages this disguise.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public EntityUid SuitEntity;
}

/// <summary>
/// Marks a worn item whose equipped (on-body) visual should be hidden, without unequipping it —
/// used by the chameleon disguise so the ninja can mimic a target whose corresponding slot is
/// empty, while keeping the item's gameplay components (e.g. ninja abilities) active.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class NinjaHiddenClothingComponent : Component;

/// <summary>
/// Snapshot of a <see cref="DetailExaminableComponent"/> state, stored for later restoration.
/// </summary>
[DataDefinition]
public sealed partial class DetailExaminableSnapshot
{
    [DataField] public string Content = string.Empty;
    [DataField] public string CharContent = string.Empty;
    [DataField] public string OOCContent = string.Empty;
    [DataField] public string TagsContent = string.Empty;
    [DataField] public string LinksContent = string.Empty;
    [DataField] public string GreenContent = string.Empty;
    [DataField] public string YellowContent = string.Empty;
    [DataField] public string RedContent = string.Empty;
    [DataField] public string NSFWContent = string.Empty;
}
