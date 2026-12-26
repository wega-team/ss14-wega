using System.Linq;
using System.Text;
using Content.Server.Pain;
using Content.Shared.Armor;
using Content.Shared.Body;
using Content.Shared.Body.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Database;
using Content.Shared.Examine;
using Content.Shared.FixedPoint;
using Content.Shared.Humanoid;
using Content.Shared.Implants.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Content.Shared.Standing;
using Content.Shared.Stunnable;
using Content.Shared.Surgery;
using Content.Shared.Surgery.Components;
using Content.Shared.Traits.Assorted;
using Content.Shared.Zombies;
using Robust.Server.GameObjects;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.Surgery;

public sealed partial class SurgerySystem
{
    [Dependency] private PainSystem _pain = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private PhysicsSystem _physics = default!;
    [Dependency] private MovementModStatusSystem _movementMod = default!;

    private static readonly SoundSpecifier GibSound = new SoundPathSpecifier("/Audio/Effects/gib3.ogg");

    private const float LimbLossDamageThreshold = 60f;
    private const float LimbLossDamageRange = 90f;
    private const float LimbLossMaxChance = 0.6f;
    private const float SecondLimbLossModifier = 0.5f;

    public static float GetExplosionLimbLossChance(float damage)
    {
        var t = Math.Clamp((damage - LimbLossDamageThreshold) / LimbLossDamageRange, 0f, 1f);
        return t * t * LimbLossMaxChance;
    }

    private void InternalDamageInitialize()
    {
        SubscribeLocalEvent<OperatedComponent, OrganRemovedFromEvent>(OnOrganRemoved);
        SubscribeLocalEvent<OperatedComponent, DamageDealtEvent>(OnDamage);
        SubscribeLocalEvent<OperatedComponent, ExaminedEvent>(OnOperatedExamined);
    }

    #region Process damage

    private void OnOrganRemoved(Entity<OperatedComponent> ent, ref OrganRemovedFromEvent args)
    {
        if (TerminatingOrDeleted(ent.Owner) || !TryComp<OrganComponent>(args.Organ, out var organComp)
            || !HasComp<BodyComponent>(ent))
            return;

        var categoryId = organComp.Category?.Id;

        if (categoryId != null)
        {
            if (categoryId.Contains("Arm"))
            {
                RemoveDependentOrgan(ent, args.Organ, "Hand");
            }
            else if (categoryId.Contains("Leg"))
            {
                RemoveDependentOrgan(ent, args.Organ, "Foot");
                _stun.TryKnockdown(ent.Owner, TimeSpan.FromSeconds(2f), true, false);
            }
        }
    }

    private void RemoveDependentOrgan(Entity<OperatedComponent> ent, EntityUid parentOrgan, string dependentType)
    {
        if (Terminating(ent))
            return;

        if (!TryComp<BodyComponent>(ent, out var body) || body.Organs == null)
            return;

        if (!TryComp<OrganComponent>(parentOrgan, out var parentComp))
            return;

        var parentCategory = parentComp.Category?.Id;
        if (parentCategory == null)
            return;

        string side = parentCategory.Contains("Left") ? "Left"
            : parentCategory.Contains("Right") ? "Right"
            : "";

        if (string.IsNullOrEmpty(side))
            return;

        string dependentCategory = $"{dependentType}{side}";

        EntityUid? dependentOrgan = null;
        foreach (var organ in body.Organs.ContainedEntities)
        {
            if (TryComp<OrganComponent>(organ, out var organComp) && organComp.Category?.Id == dependentCategory)
            {
                dependentOrgan = organ;
                break;
            }
        }

        if (dependentOrgan == null)
            return;

        _container.Remove(dependentOrgan.Value, body.Organs);

        _transform.SetCoordinates(dependentOrgan.Value, Transform(ent).Coordinates);
        _physics.ApplyLinearImpulse(dependentOrgan.Value, _random.NextVector2() * 15f);
    }

    private void OnDamage(Entity<OperatedComponent> ent, ref DamageDealtEvent args)
    {
        if (HasComp<GodmodeComponent>(ent) || HasComp<ZombieComponent>(ent))
            return;

        if (args.Damage.GetTotal() <= 0 || args.Origin == null)
            return;

        ProcessDamageTypes(ent, args.Damage);
        if (args.Damage.DamageDict.TryGetValue(SlashDamage, out var slashDamage))
            TryLoseRandomOrgan(ent, args.Origin.Value, slashDamage.Float());
    }

    private void ProcessDamageTypes(Entity<OperatedComponent> ent, DamageSpecifier damageDelta)
    {
        foreach (var (typeId, damage) in damageDelta.DamageDict)
        {
            if (damage <= 0)
                continue;

            var possibleDamages = GetMatchingDamagePrototypes(typeId);
            if (possibleDamages.Count == 0)
                continue;

            var type = _random.Pick(possibleDamages);
            if (damage < type.MinDamage)
                continue;

            TryAddInternalDamages(ent, type);
        }
    }

    private void TryLoseRandomOrgan(Entity<OperatedComponent> patient, EntityUid damager, float slashDamage)
    {
        if (slashDamage < 15f)
            return;

        if (_random.Prob(0.005f * patient.Comp.LimbLossChance))
        {
            _inventory.TryGetSlotEntity(patient, "head", out var headItem);
            if (!headItem.HasValue || !HasComp<ArmorComponent>(headItem))
            {
                TryDecapitate(patient, damager);
                return;
            }
        }

        float baseChance = Math.Min(slashDamage * 0.005f, 0.1f);
        if (TryComp<BloodstreamComponent>(patient, out var bloodstream))
            baseChance += Math.Min(bloodstream.BleedAmount * 0.005f, 0.05f);

        if (!_random.Prob(baseChance * patient.Comp.LimbLossChance))
            return;

        // Get all organs that are limbs (arms, legs, hands, feet)
        if (!TryComp<BodyComponent>(patient, out var body) || body.Organs == null)
            return;

        var limbs = body.Organs.ContainedEntities
            .Where(organ =>
            {
                if (!TryComp<OrganComponent>(organ, out var organComp))
                    return false;

                var categoryId = organComp.Category?.Id;
                return categoryId != null &&
                    (categoryId.Contains("Arm")
                        || categoryId.Contains("Hand")
                        || categoryId.Contains("Leg")
                        || categoryId.Contains("Foot"));
            })
            .ToList();

        if (limbs.Count == 0)
            return;

        var limbToRemove = _random.Pick(limbs);

        _container.Remove(limbToRemove, body.Organs);
        _popup.PopupEntity(Loc.GetString("surgery-limb-torn-off", ("limb", Name(limbToRemove))), patient, PopupType.SmallCaution);

        _audio.PlayPvs(GibSound, patient);
        if (!_mobState.IsDead(patient) && !HasComp<PainNumbnessStatusEffectComponent>(patient) && !HasComp<SyntheticOperatedComponent>(patient))
            _chat.TryEmoteWithoutChat(patient, ProtoMan.Index(Scream), true);

        _pain.AdjustPain(patient, "Physical", 250f);
        if (HasComp<BloodstreamComponent>(patient))
            _bloodstream.TryModifyBleedAmount(patient.Owner, 5f);

        var xform = Transform(patient);
        _transform.SetCoordinates(limbToRemove, xform.Coordinates);
        _physics.ApplyLinearImpulse(limbToRemove, _random.NextVector2() * 20f);

        _admin.Add(LogType.Damaged, LogImpact.High, $"{ToPrettyString(damager):user} cuts off a {Name(limbToRemove)} from {ToPrettyString(patient):target}");
    }

    public void TryDecapitate(EntityUid patient, EntityUid damager)
    {
        if (!TryComp<BodyComponent>(patient, out var body) || body.Organs == null)
            return;

        EntityUid? head = null;
        foreach (var organ in body.Organs.ContainedEntities)
        {
            if (!TryComp<OrganComponent>(organ, out var organComp))
                continue;

            var categoryId = organComp.Category?.Id;
            if (categoryId != null && categoryId.Contains("Head"))
            {
                head = organ;
                break;
            }
        }

        if (head == null)
            return;

        // Remove head
        _container.Remove(head.Value, body.Organs);
        _popup.PopupEntity(Loc.GetString("surgery-decapitated"), patient, PopupType.MediumCaution);

        _audio.PlayPvs(GibSound, patient);

        // Synthetics ignore head loss.
        if (!HasComp<SyntheticOperatedComponent>(patient))
        {
            var damage = new DamageSpecifier { DamageDict = { { SlashDamage, 200 } } };
            _damage.TryChangeDamage(patient, damage, true);
        }

        if (HasComp<BloodstreamComponent>(patient))
            _bloodstream.TryModifyBleedAmount(patient, 10f);

        _transform.SetCoordinates(head.Value, Transform(patient).Coordinates);
        _physics.ApplyLinearImpulse(head.Value, _random.NextVector2() * 40f);

        _admin.Add(LogType.Damaged, LogImpact.High, $"{ToPrettyString(damager):user} cuts off a HEAD from {ToPrettyString(patient):target}");
    }

    public void ExplosionLimbLoss(EntityUid patient, FixedPoint2 damage)
    {
        if (!HasComp<OperatedComponent>(patient) || HasComp<GodmodeComponent>(patient))
            return;

        var chance = GetExplosionLimbLossChance(damage.Float());
        if (!_random.Prob(chance))
            return;

        if (!TryComp<BodyComponent>(patient, out var body) || body.Organs == null)
            return;

        var limbs = body.Organs.ContainedEntities
            .Where(organ =>
            {
                if (!TryComp<OrganComponent>(organ, out var organComp))
                    return false;

                var categoryId = organComp.Category?.Id;
                return categoryId != null &&
                    (categoryId.Contains("Arm")
                        || categoryId.Contains("Hand")
                        || categoryId.Contains("Leg")
                        || categoryId.Contains("Foot"));
            })
            .ToList();

        if (limbs.Count == 0)
            return;

        var limbsToRemove = _random.Prob(chance * SecondLimbLossModifier) ? 2 : 1;
        for (int i = 0; i < limbsToRemove && limbs.Count > 0; i++)
        {
            var limbToRemove = _random.Pick(limbs);
            limbs.Remove(limbToRemove);

            _container.Remove(limbToRemove, body.Organs);
            _popup.PopupEntity(Loc.GetString("surgery-explosion-limb-torn-off", ("limb", Name(limbToRemove).ToUpper())), patient, PopupType.MediumCaution);

            if (HasComp<BloodstreamComponent>(patient))
                _bloodstream.TryModifyBleedAmount(patient, 5f);

            _audio.PlayPvs(GibSound, patient);
            if (!_mobState.IsDead(patient) && !HasComp<PainNumbnessStatusEffectComponent>(patient) && !HasComp<SyntheticOperatedComponent>(patient))
                _chat.TryEmoteWithoutChat(patient, ProtoMan.Index(Scream), true);

            _transform.SetCoordinates(limbToRemove, Transform(patient).Coordinates);
            _physics.ApplyLinearImpulse(limbToRemove, _random.NextVector2() * (50f + (float)damage));

            _admin.Add(LogType.Damaged, LogImpact.High, $"The limb {Name(limbToRemove)} blown off by the explosion from {ToPrettyString(patient):target}");
        }
    }

    private List<InternalDamagePrototype> GetMatchingDamagePrototypes(string id)
    {
        return ProtoMan.EnumeratePrototypes<InternalDamagePrototype>()
            .Where(p => p.SupportedTypes.Contains(id)).ToList();
    }

    private void TryAddInternalDamages(Entity<OperatedComponent> ent, InternalDamagePrototype possibleDamage)
    {
        if (!TryComp<HumanoidProfileComponent>(ent, out var humanoidAppearance)
            || possibleDamage.BlacklistSpecies != null && possibleDamage.BlacklistSpecies.Contains(humanoidAppearance.Species))
            return;

        float armorModifier = 1f;
        if (_inventory.TryGetSlotEntity(ent, "outerClothing", out var clothing)
            && HasComp<ArmorComponent>(clothing))
            armorModifier = 0.6f;

        if (!_random.Prob(possibleDamage.Chance * armorModifier))
            return;

        var bodyPart = SelectBodyPart(ent.Owner, possibleDamage);
        if (bodyPart != null)
        {
            AddInternalDamage(ent.Comp, possibleDamage.ID, bodyPart);
        }
    }

    private string? SelectBodyPart(EntityUid patient, InternalDamagePrototype damageProto)
    {
        if (!TryComp<BodyComponent>(patient, out var body) || body.Organs == null)
            return null;

        var bodyParts = body.Organs.ContainedEntities
            .Where(organ =>
                Parts.Any(tag => _tag.HasTag(organ, tag))
                && !HasComp<SubdermalImplantComponent>(organ))
            .Select(organ => GetOrganName(organ))
            .ToList();

        if (bodyParts.Count == 0)
            return null;

        var availableParts = damageProto.BlacklistPart != null
            ? bodyParts.Where(p => !damageProto.BlacklistPart.Contains(p)).ToList()
            : bodyParts;

        return availableParts.Count > 0 ? _random.Pick(availableParts) : null;
    }

    private string GetOrganName(EntityUid organ)
    {
        if (TryComp<OrganComponent>(organ, out var organComp))
        {
            var categoryId = organComp.Category?.Id;
            if (categoryId != null)
                return categoryId.ToLower();
        }
        return Name(organ).ToLower();
    }

    public override bool TryAddInternalDamage(EntityUid target, string damageId, OperatedComponent? component = null, string? bodyPart = null)
    {
        if (!Resolve(target, ref component))
            return false;

        if (!ProtoMan.TryIndex<InternalDamagePrototype>(damageId, out var damageProto))
            return false;

        if (!TryComp<HumanoidProfileComponent>(target, out var humanoidAppearance) || damageProto.BlacklistSpecies != null
            && damageProto.BlacklistSpecies.Contains(humanoidAppearance.Species))
            return false;

        if (bodyPart != null)
        {
            if (!TryComp<BodyComponent>(target, out var body) || body.Organs == null)
                return false;

            var organEntity = body.Organs.ContainedEntities.FirstOrDefault(organ =>
                GetOrganName(organ).Equals(bodyPart, StringComparison.OrdinalIgnoreCase));

            if (!Parts.Any(tag => _tag.HasTag(organEntity, tag)) || HasComp<SubdermalImplantComponent>(organEntity))
                return false;
        }
        else
        {
            bodyPart = SelectBodyPart(target, damageProto);
            if (bodyPart == null)
                return false;
        }

        AddInternalDamage(component, damageId, bodyPart);
        return true;
    }

    private void AddInternalDamage(OperatedComponent component, ProtoId<InternalDamagePrototype> damageId, string? bodyPart)
    {
        if (!component.InternalDamages.TryGetValue(damageId, out var bodyParts))
        {
            bodyParts = new List<string>();
            component.InternalDamages.Add(damageId, bodyParts);
        }

        if (bodyPart != null && !bodyParts.Contains(bodyPart.ToLower()))
            bodyParts.Add(bodyPart.ToLower());
    }

    public override bool TryRemoveInternalDamage(EntityUid target, DamageCategory category, OperatedComponent? component = null)
    {
        if (!Resolve(target, ref component, true))
            return false;

        var toRemove = new List<ProtoId<InternalDamagePrototype>>();
        foreach (var (proto, _) in component.InternalDamages)
        {
            if (!ProtoMan.TryIndex(proto, out var dmgProto))
                continue;
            if (dmgProto.Category == category)
                toRemove.Add(proto);
        }

        if (toRemove.Count == 0)
            return false;

        foreach (var id in toRemove)
            component.InternalDamages.Remove(id);

        return true;
    }

    public override bool TryRemoveInternalDamage(EntityUid target, string damageId, string bodyPart, OperatedComponent? component = null)
    {
        if (!Resolve(target, ref component, false))
            return false;

        if (!component.InternalDamages.TryGetValue(damageId, out var damagedParts))
            return false;

        if (!damagedParts.Remove(bodyPart.ToLower()))
            return false;

        if (damagedParts.Count == 0)
        {
            component.InternalDamages.Remove(damageId);
        }

        return true;
    }

    public override bool TryRemoveInternalDamage(EntityUid target, string damageId, OperatedComponent? component = null)
    {
        if (!Resolve(target, ref component, false))
            return false;

        return component.InternalDamages.Remove(damageId);
    }

    #endregion

    #region Examine

    private void OnOperatedExamined(Entity<OperatedComponent> entity, ref ExaminedEvent args)
    {
        if (entity.Comp.InternalDamages.Count == 0)
            return;

        if (args.IsInDetailsRange)
        {
            var message = new StringBuilder();
            foreach (var (damageProtoId, _) in entity.Comp.InternalDamages)
            {
                if (!ProtoMan.TryIndex(damageProtoId, out InternalDamagePrototype? damageProto))
                    continue;

                if (!string.IsNullOrEmpty(damageProto.BodyVisuals))
                {
                    message.Append($"{Loc.GetString(damageProto.BodyVisuals)}\n");
                }
            }

            if (message.Length > 0)
            {
                args.AddMarkup(message.ToString());
            }
        }
    }

    #endregion

    #region Taking damage

    private void ProcessInternalDamages(EntityUid uid, OperatedComponent operated)
    {
        var damagesToRemove = new List<(ProtoId<InternalDamagePrototype> DamageId, string? BodyPart)>();
        foreach (var (damageId, bodyParts) in operated.InternalDamages)
        {
            if (!ProtoMan.TryIndex(damageId, out var damageProto))
                continue;

            if (damageProto.Category is DamageCategory.PhysicalTrauma or DamageCategory.Burns)
            {
                foreach (var bodyPart in bodyParts)
                {
                    if (_random.Prob(0.02f))
                    {
                        damagesToRemove.Add((damageId, bodyPart));
                    }
                }
            }

            if (!_random.Prob(0.10f))
                continue;

            ApplyDamageEffects(uid, damageProto, bodyParts);
        }

        foreach (var (damageId, bodyPart) in damagesToRemove)
        {
            if (bodyPart == null)
            {
                operated.InternalDamages.Remove(damageId);
            }
            else if (operated.InternalDamages.TryGetValue(damageId, out var parts))
            {
                parts.Remove(bodyPart);
                if (parts.Count == 0)
                {
                    operated.InternalDamages.Remove(damageId);
                }
            }
        }
    }

    private void ApplyDamageEffects(EntityUid patient, InternalDamagePrototype damageProto, List<string> bodyParts)
    {
        if (bodyParts.Count == 0)
            return;

        var severityMod = _random.NextFloat(0.5f, 1.5f);
        var severity = Math.Min(bodyParts.Count * damageProto.Severity * severityMod, 3f);

        switch (damageProto.Category)
        {
            case DamageCategory.PhysicalTrauma:
                HandlePhysicalTrauma(patient, severity, bodyParts);
                break;

            case DamageCategory.Burns:
                HandleBurns(patient, severity, bodyParts);
                break;

            case DamageCategory.Fractures:
                HandleFractures(patient, severity, bodyParts);
                break;

            case DamageCategory.InternalBleeding:
                HandleInternalBleeding(patient, severity, bodyParts);
                break;

            case DamageCategory.CriticalBurns:
                HandleCriticalBurns(patient, severity, bodyParts);
                break;

            case DamageCategory.ForeignObjects:
                HandleForeignObjects(patient, severity, bodyParts);
                break;

            default: break;
        }
    }

    private void HandlePhysicalTrauma(EntityUid patient, float severity, List<string> bodyParts)
    {
        _pain.AdjustPain(patient, "Physical", 10 * severity);

        foreach (var part in bodyParts)
        {
            var painType = GetPainTypeForBodyPart(part);
            _pain.AdjustPain(patient, painType, 5 * severity);
        }
    }

    private void HandleBurns(EntityUid patient, float severity, List<string> bodyParts)
    {
        _pain.AdjustPain(patient, "Burn", 8 * severity);

        if (bodyParts.Any(p => p.Contains("head") || p.Contains("torso")))
        {
            _pain.AdjustPain(patient, "CriticalBurn", 5 * severity);
        }
    }

    private void HandleFractures(EntityUid patient, float severity, List<string> bodyParts)
    {
        foreach (var part in bodyParts)
        {
            var painType = part.Contains("arm") ? "ArmFracture" :
                        part.Contains("leg") ? "LegFracture" :
                        "BoneFracture";

            _pain.AdjustPain(patient, painType, 15 * severity);

            float dropProb = Math.Min(0.3f * severity, 1f);
            if (part.Contains("arm") && _random.Prob(dropProb))
            {
                var dropEvent = new DropHandItemsEvent();
                RaiseLocalEvent(patient, ref dropEvent);
            }

            if (part.Contains("leg"))
            {
                _movementMod.TryUpdateMovementSpeedModDuration(patient, MovementModStatusSystem.Slowdown, TimeSpan.FromSeconds(Math.Min(5 * severity, 10)),
                    0.5f, 0.3f);

                if (bodyParts.Count(p => p.Contains("leg")) >= 2)
                {
                    _stun.TryKnockdown(patient, TimeSpan.FromSeconds(Math.Min(3 * severity, 5)), true);
                }
            }
        }
    }

    private void HandleInternalBleeding(EntityUid patient, float severity, List<string> bodyParts)
    {
        if (TryComp<BloodstreamComponent>(patient, out _))
        {
            _bloodstream.TryModifyBleedAmount(patient, 0.75f * severity);

            float bloodLossProb = Math.Min(0.3f * severity, 1f);
            if (_random.Prob(bloodLossProb))
            {
                _bloodstream.TryModifyBloodLevel(patient, -0.1f * severity);
            }
        }

        _pain.AdjustPain(patient, "Internal", 12 * severity);
    }

    private void HandleCriticalBurns(EntityUid patient, float severity, List<string> bodyParts)
    {
        _pain.AdjustPain(patient, "CriticalBurn", 25 * severity);

        float stunProb = Math.Min(0.15f * severity, 1f);
        if (_random.Prob(stunProb))
        {
            _stun.TryUpdateStunDuration(patient, TimeSpan.FromSeconds(3 * severity));
            _jittering.DoJitter(patient, TimeSpan.FromSeconds(15), true);
        }
    }

    private void HandleForeignObjects(EntityUid patient, float severity, List<string> bodyParts)
    {
        _pain.AdjustPain(patient, "ForeignObject", 15 * severity);

        float infectionProb = Math.Min(0.05f * severity, 1f);
        if (_random.Prob(infectionProb))
        {
            _disease.TryAddDisease(patient, "BloodInfection");
        }

        float sharpPainProb = Math.Min(0.4f * severity, 1f);
        if (_random.Prob(sharpPainProb))
        {
            _pain.AdjustPain(patient, "SharpPain", 30);
        }
    }

    private string GetPainTypeForBodyPart(string bodyPart)
    {
        return bodyPart switch
        {
            var s when s.Contains("head") => "HeadTrauma",
            var s when s.Contains("torso") => "TorsoTrauma",
            var s when s.Contains("arm") => "ArmTrauma",
            var s when s.Contains("leg") => "LegTrauma",
            _ => "LocalizedPain"
        };
    }

    #endregion
}
