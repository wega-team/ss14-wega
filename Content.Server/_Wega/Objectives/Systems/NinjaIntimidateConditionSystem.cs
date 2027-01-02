using Content.Server.Objectives.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Mind;
using Content.Shared.Ninja.Components;
using Content.Shared.Objectives.Components;
using Content.Shared.Roles.Jobs;
using Robust.Shared.Random;

namespace Content.Server.Objectives.Systems;

/// <summary>
/// Progress handler for <see cref="NinjaIntimidateConditionComponent"/>.
/// Accumulates damage dealt to the target through <see cref="NinjaIntimidateTrackerComponent"/>.
/// </summary>
public sealed partial class NinjaIntimidateConditionSystem : EntitySystem
{
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private MetaDataSystem _metaData = default!;
    [Dependency] private SharedJobSystem _job = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private TargetObjectiveSystem _target = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<NinjaIntimidateConditionComponent, ObjectiveAfterAssignEvent>(OnAfterAssign,
            after: [typeof(TargetObjectiveSystem)]);

        SubscribeLocalEvent<NinjaIntimidateTrackerComponent, DamageDealtEvent>(OnTrackerDamageChanged);
        SubscribeLocalEvent<NinjaIntimidateConditionComponent, ObjectiveGetProgressEvent>(OnGetProgress);
        SubscribeLocalEvent<NinjaIntimidateConditionComponent, ComponentShutdown>(OnShutdown);
    }

    private void OnAfterAssign(EntityUid uid, NinjaIntimidateConditionComponent comp, ref ObjectiveAfterAssignEvent args)
    {
        comp.DamageThreshold = _random.NextFloat(comp.MinDamage, comp.MaxDamage);
        if (!_target.GetTarget(uid, out var targetMind))
            return;

        if (!TryComp<MindComponent>(targetMind, out var mind) || mind.OwnedEntity == null)
            return;

        comp.TrackedEntity = mind.OwnedEntity;
        var tracker = EnsureComp<NinjaIntimidateTrackerComponent>(mind.OwnedEntity.Value);
        tracker.ConditionEntity = uid;

        var targetName = mind.CharacterName ?? "Unknown";
        var jobName = _job.MindTryGetJobName(targetMind.Value);
        _metaData.SetEntityName(uid,
            Loc.GetString("objective-condition-ninja-intimidate-title",
                ("targetName", targetName),
                ("job", jobName),
                ("threshold", (int) comp.DamageThreshold)),
            args.Meta);
    }

    private void OnTrackerDamageChanged(EntityUid uid, NinjaIntimidateTrackerComponent tracker, DamageDealtEvent args)
    {
        if (!args.AnyPositive)
            return;

        if (!TryComp<NinjaIntimidateConditionComponent>(tracker.ConditionEntity, out var cond))
            return;

        if (!HasComp<SpaceNinjaComponent>(args.Origin))
            return;

        cond.AccumulatedDamage += args.Total.Float();
    }

    private void OnGetProgress(EntityUid uid, NinjaIntimidateConditionComponent comp, ref ObjectiveGetProgressEvent args)
    {
        if (!_target.GetTarget(uid, out var targetMind))
            return;

        if (!TryComp<MindComponent>(targetMind, out var mind))
            return;

        if (_mind.IsCharacterDeadIc(mind))
        {
            args.Progress = 0f;
            return;
        }

        args.Progress = MathF.Min(comp.AccumulatedDamage / comp.DamageThreshold, 1f);
    }

    private void OnShutdown(EntityUid uid, NinjaIntimidateConditionComponent comp, ComponentShutdown args)
    {
        if (comp.TrackedEntity is { } tracked && !TerminatingOrDeleted(tracked))
            RemComp<NinjaIntimidateTrackerComponent>(tracked);
    }
}
