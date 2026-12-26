using Content.Shared.Actions;
using Content.Shared.NameIdentifier;
using Content.Shared.NameModifier.EntitySystems;
using Content.Shared.Ninja.Components;
using Content.Shared.Random.Helpers;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.Ninja.Systems;

/// <summary>
/// Handles the chameleon module's disguise toggle for ninja borgs.
/// Toggles between the ninja skin and the service-borg disguise skin,
/// and swaps the entity name/description to prevent metagaming.
/// </summary>
public sealed partial class NinjaBorgChameleonSystem : EntitySystem
{
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private MetaDataSystem _meta = default!;
    [Dependency] private NameModifierSystem _nameModifier = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private IPrototypeManager _prototype = default!;

    #region Lifecycle

    [SubscribeLocalEvent]
    private void OnInit(Entity<NinjaBorgChameleonComponent> ent, ref ComponentInit args)
    {
        _actions.AddAction(ent.Owner, ref ent.Comp.ToggleActionEntity, ent.Comp.ToggleAction);
    }

    [SubscribeLocalEvent]
    private void OnShutdown(Entity<NinjaBorgChameleonComponent> ent, ref ComponentShutdown args)
    {
        _actions.RemoveAction(ent.Owner, ent.Comp.ToggleActionEntity);
        if (TerminatingOrDeleted(ent))
            return;

        RemComp<NinjaBorgChameleonDisguisedComponent>(ent);
        if (!ent.Comp.IsDisguised)
            return;

        EnsureComp<NinjaBorgVisualsComponent>(ent);
        RestoreName(ent, ent.Comp);
    }

    #endregion

    #region Disguise toggle

    [SubscribeLocalEvent]
    private void OnToggle(Entity<NinjaBorgChameleonComponent> ent, ref NinjaBorgToggleChameleonEvent args)
    {
        var comp = ent.Comp;
        comp.IsDisguised = !comp.IsDisguised;

        if (comp.IsDisguised)
        {
            RemComp<NinjaBorgVisualsComponent>(ent);
            EnsureComp<NinjaBorgChameleonDisguisedComponent>(ent);
            ApplyDisguiseName(ent, comp);
        }
        else
        {
            RemComp<NinjaBorgChameleonDisguisedComponent>(ent);
            EnsureComp<NinjaBorgVisualsComponent>(ent);
            RestoreName(ent, comp);
        }

        args.Handled = true;
    }

    #endregion

    #region Name manipulation

    private void ApplyDisguiseName(Entity<NinjaBorgChameleonComponent> ent, NinjaBorgChameleonComponent comp)
    {
        comp.OriginalName = _nameModifier.GetBaseName((ent, null));
        comp.OriginalDescription = MetaData(ent).EntityDescription;

        if (TryComp<NameIdentifierComponent>(ent, out var nameId))
        {
            comp.OriginalIdentifier = nameId.FullIdentifier;

            var newId = _random.Next(1000, 10000);
            var synthName = Loc.GetString("name-identifier-format-silicon", ("number", newId));
            nameId.FullIdentifier = $"({synthName})";
            Dirty(ent, nameId);
        }

        var dataset = _prototype.Index(comp.DisguisedNameDataset);
        comp.PickedDisguiseName = _random.Pick(dataset);

        _meta.SetEntityName(ent, comp.PickedDisguiseName);
        _meta.SetEntityDescription(ent, Loc.GetString(comp.DisguisedDescription));
    }

    private void RestoreName(Entity<NinjaBorgChameleonComponent> ent, NinjaBorgChameleonComponent comp)
    {
        if (comp.OriginalIdentifier != null && TryComp<NameIdentifierComponent>(ent, out var nameId))
        {
            nameId.FullIdentifier = comp.OriginalIdentifier;
            Dirty(ent, nameId);
        }

        if (comp.OriginalName != null)
        {
            _meta.SetEntityName(ent, comp.OriginalName);
        }

        if (comp.OriginalDescription != null)
        {
            _meta.SetEntityDescription(ent, comp.OriginalDescription);
        }

        comp.OriginalName = null;
        comp.OriginalDescription = null;
        comp.OriginalIdentifier = null;
    }

    #endregion
}
