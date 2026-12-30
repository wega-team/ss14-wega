using Content.Shared._Wega.Implants.Components;
using Content.Shared.DisplacementMap;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Markings;
using JetBrains.Annotations;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;

namespace Content.Shared.Body;

public abstract partial class SharedVisualBodySystem
{
    [SubscribeLocalEvent]
    private void OnBodyPartImplantAdded(Entity<VisualBodyComponent> ent, ref BodyPartImplantAddedEvent args)
    {
        if (!TryComp<OrganComponent>(args.Part.Owner, out var organComp)
            || organComp.Category is not { } category)
            return;

        if (!_container.TryGetContainer(ent, BodyComponent.ContainerID, out var container))
            return;

        foreach (var organ in container.ContainedEntities)
        {
            if (TryComp<VisualOrganComponent>(organ, out var visualOrgan))
            {
                var profiles = new Dictionary<ProtoId<OrganCategoryPrototype>, OrganProfileData>
                {
                    { category, visualOrgan.Profile }
                };
                var evt = new ApplyOrganProfileDataEvent(null, profiles);
                RaiseLocalEvent(ent, ref evt);
                return;
            }
        }
    }

        /// <summary>
    /// Clears all markings from every <see cref="VisualOrganMarkingsComponent"/> organ in the body.
    /// Call this before <see cref="ApplyProfileTo"/> when restoring a body to its original appearance
    /// so that species-specific markings from a previous disguise don't bleed through.
    /// </summary>
    [PublicAPI]
    public void ClearAllMarkings(Entity<VisualBodyComponent?> ent)
    {
        if (!Resolve(ent, ref ent.Comp, false))
            return;

        var organContainer = _container.EnsureContainer<Container>(ent, BodyComponent.ContainerID);
        foreach (var organ in organContainer.ContainedEntities)
        {
            if (TryComp<VisualOrganMarkingsComponent>(organ, out var markingsComp))
                SetOrganMarkings((organ, markingsComp), [], []);
        }
    }

    /// <summary>
    /// Captures the current <see cref="PrototypeLayerData"/> reference for every
    /// <see cref="VisualOrganComponent"/> organ in the body.
    /// Store the result and pass it to <see cref="RestoreOrganAppearances"/> to undo any
    /// RSI / state changes that <c>CopyAppearanceFrom</c> applies during a disguise.
    /// </summary>
    [PublicAPI]
    public Dictionary<EntityUid, OrganAppearanceSnapshot> SaveOrganAppearances(Entity<VisualBodyComponent?> ent)
    {
        var saved = new Dictionary<EntityUid, OrganAppearanceSnapshot>();
        if (!Resolve(ent, ref ent.Comp, false))
            return saved;

        var organContainer = _container.EnsureContainer<Container>(ent, BodyComponent.ContainerID);
        foreach (var organ in organContainer.ContainedEntities)
        {
            if (TryComp<VisualOrganComponent>(organ, out var visualOrgan))
                saved[organ] = new(ClonePrototypeLayerData(visualOrgan.Data), visualOrgan.Displacement);
        }

        return saved;
    }

    /// <summary>
    /// Re-applies the <see cref="PrototypeLayerData"/> references saved by
    /// <see cref="SaveOrganAppearances"/>, restoring each organ's RSI path and state.
    /// Call this before <see cref="ApplyProfileTo"/> on revert so that
    /// <c>SexStateOverrides</c> are resolved against the correct species RSI.
    /// </summary>
    [PublicAPI]
    public void RestoreOrganAppearances(Dictionary<EntityUid, OrganAppearanceSnapshot> saved)
    {
        foreach (var (organ, data) in saved)
        {
            if (TryComp<VisualOrganComponent>(organ, out var visualOrgan))
                SetOrganAppearance((organ, visualOrgan), data.Data, data.Displacement);
        }
    }

    /// <summary>
    /// Captures the current markings for every <see cref="VisualOrganMarkingsComponent"/> organ.
    /// Pass the result to <see cref="RestoreOrganMarkings"/> to undo markings copied by a disguise.
    /// </summary>
    [PublicAPI]
    public Dictionary<EntityUid, OrganMarkingSnapshot> SaveOrganMarkings(Entity<VisualBodyComponent?> ent)
    {
        var saved = new Dictionary<EntityUid, OrganMarkingSnapshot>();
        if (!Resolve(ent, ref ent.Comp, false))
            return saved;

        var organContainer = _container.EnsureContainer<Container>(ent, BodyComponent.ContainerID);
        foreach (var organ in organContainer.ContainedEntities)
        {
            if (!TryComp<VisualOrganMarkingsComponent>(organ, out var markingsComp))
                continue;

            var copy = new Dictionary<HumanoidVisualLayers, List<Marking>>();
            foreach (var (layer, marks) in markingsComp.Markings)
                copy[layer] = new List<Marking>(marks);
            saved[organ] = new(copy, new(markingsComp.MarkingsDisplacement), new(markingsComp.HideableLayers));
        }
        return saved;
    }

    /// <summary>
    /// Restores organ markings previously captured by <see cref="SaveOrganMarkings"/>.
    /// Organs not present in <paramref name="saved"/> are cleared.
    /// </summary>
    [PublicAPI]
    public void RestoreOrganMarkings(Entity<VisualBodyComponent?> ent, Dictionary<EntityUid, OrganMarkingSnapshot> saved)
    {
        if (!Resolve(ent, ref ent.Comp, false))
            return;

        var organContainer = _container.EnsureContainer<Container>(ent, BodyComponent.ContainerID);
        foreach (var organ in organContainer.ContainedEntities)
        {
            if (!TryComp<VisualOrganMarkingsComponent>(organ, out var markingsComp))
                continue;

            if (saved.TryGetValue(organ, out var data))
                SetOrganMarkings((organ, markingsComp), data.Markings, data.Displacement, data.HideableLayers);
            else
                SetOrganMarkings((organ, markingsComp), [], []);
        }
    }

    /// <summary>
    /// Captures each organ's <see cref="OrganProfileData"/> (skin/eye colour, sex) keyed by organ.
    /// Pass to <see cref="RestoreOrganProfiles"/> to undo a disguise's colour changes.
    /// </summary>
    [PublicAPI]
    public Dictionary<EntityUid, OrganProfileData> SaveOrganProfiles(Entity<VisualBodyComponent?> ent)
    {
        var saved = new Dictionary<EntityUid, OrganProfileData>();
        if (!Resolve(ent, ref ent.Comp, false))
            return saved;

        var organContainer = _container.EnsureContainer<Container>(ent, BodyComponent.ContainerID);
        foreach (var organ in organContainer.ContainedEntities)
        {
            if (TryComp<VisualOrganComponent>(organ, out var visualOrgan))
                saved[organ] = visualOrgan.Profile;
        }
        return saved;
    }

    /// <summary>
    /// Restores organ profiles previously captured by <see cref="SaveOrganProfiles"/>.
    /// </summary>
    [PublicAPI]
    public void RestoreOrganProfiles(Dictionary<EntityUid, OrganProfileData> saved)
    {
        foreach (var (organ, profile) in saved)
        {
            if (TryComp<VisualOrganComponent>(organ, out var visualOrgan))
                SetOrganProfile((organ, visualOrgan), profile);
        }
    }

    /// <summary>
    /// Copies each matching organ's <see cref="OrganProfileData"/> (skin/eye colour, sex) from
    /// <paramref name="source"/> to <paramref name="target"/>, matched by organ layer.
    /// </summary>
    [PublicAPI]
    public void CopyOrganProfilesFrom(Entity<BodyComponent?> source, Entity<BodyComponent?> target)
    {
        if (!Resolve(source, ref source.Comp) || !Resolve(target, ref target.Comp))
            return;

        var sourceContainer = _container.EnsureContainer<Container>(source, BodyComponent.ContainerID);
        var targetContainer = _container.EnsureContainer<Container>(target, BodyComponent.ContainerID);

        foreach (var targetOrgan in targetContainer.ContainedEntities)
        {
            if (!TryComp<VisualOrganComponent>(targetOrgan, out var targetVisual))
                continue;

            foreach (var sourceOrgan in sourceContainer.ContainedEntities)
            {
                if (!TryComp<VisualOrganComponent>(sourceOrgan, out var sourceVisual))
                    continue;

                if (!sourceVisual.Layer.Equals(targetVisual.Layer))
                    continue;

                SetOrganProfile((targetOrgan, targetVisual), sourceVisual.Profile);
                break;
            }
        }
    }

    /// <summary>
    /// Sets an organ's <see cref="OrganProfileData"/> and re-applies its colour, mirroring
    /// the logic in OnVisualOrganApplyProfile but for a single explicit organ.
    /// </summary>
    private void SetOrganProfile(Entity<VisualOrganComponent> ent, OrganProfileData profile)
    {
        ent.Comp.Profile = profile;
        Dirty(ent);

        if (ent.Comp.Layer.Equals(HumanoidVisualLayers.Eyes))
            SetOrganColor(ent, profile.EyeColor);
        else
            SetOrganColor(ent, profile.SkinColor);
    }

    private static PrototypeLayerData ClonePrototypeLayerData(PrototypeLayerData src)
    {
        return new PrototypeLayerData
        {
            Shader = src.Shader,
            TexturePath = src.TexturePath,
            RsiPath = src.RsiPath,
            State = src.State,
            Scale = src.Scale,
            Rotation = src.Rotation,
            Offset = src.Offset,
            Visible = src.Visible,
            Color = src.Color,
            MapKeys = src.MapKeys != null ? new HashSet<string>(src.MapKeys) : null,
            RenderingStrategy = src.RenderingStrategy,
            CopyToShaderParameters = src.CopyToShaderParameters,
            Cycle = src.Cycle,
            Loop = src.Loop,
        };
    }
}

public readonly record struct OrganAppearanceSnapshot(PrototypeLayerData Data, ProtoId<DisplacementDataPrototype>? Displacement);

public readonly record struct OrganMarkingSnapshot(
    Dictionary<HumanoidVisualLayers, List<Marking>> Markings,
    Dictionary<HumanoidVisualLayers, DisplacementData> Displacement,
    HashSet<Enum> HideableLayers);
