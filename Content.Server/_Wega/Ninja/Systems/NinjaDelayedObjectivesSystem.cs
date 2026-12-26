using Content.Server.Antag.Components;
using Content.Shared.Antag.Components;
using Content.Shared.GameTicking;
using Content.Shared.GameTicking.Rules;
using Content.Server.Ninja.Components;
using Content.Server.Objectives;
using Content.Shared.Mind;
using Content.Shared.Objectives.Components;
using Robust.Shared.Random;

namespace Content.Server.Ninja.Systems;

/// <summary>
/// Assigns ninja objectives that require crew targets (kill, frame, intimidate)
/// after crew has spawned, since PrePlayerSpawn fires before PickRandomPerson can find anyone.
/// </summary>
public sealed partial class NinjaDelayedObjectivesSystem : GameRuleSystem<NinjaDelayedObjectivesComponent>
{
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private ObjectivesSystem _objectives = default!;

    #region Assignment

    [SubscribeLocalEvent]
    private void OnJobsAssigned(RulePlayerJobsAssignedEvent args)
    {
        var query = QueryActiveRules();
        while (query.MoveNext(out var uid, out var delayed, out _, out _))
        {
            if (!TryComp<AntagSelectionComponent>(uid, out var selection))
                continue;

            foreach (var minds in selection.AssignedMinds.Values)
            {
                foreach (var (mindId, _) in minds)
                    AssignObjectives(mindId, delayed);
            }
        }
    }

    private void AssignObjectives(EntityUid mindId, NinjaDelayedObjectivesComponent delayed)
    {
        if (!TryComp<MindComponent>(mindId, out var mind))
            return;

        // Fixed objectives are always assigned first.
        foreach (var id in delayed.FixedObjectives)
            _mind.TryAddObjective(mindId, mind, id);

        var difficulty = 0f;
        foreach (var set in delayed.Sets)
        {
            if (!_random.Prob(set.Prob))
                continue;

            difficulty = AssignRandomSetObjectives(mindId, mind, set, difficulty, delayed.MaxDifficulty);
        }
    }

    /// <summary>
    /// Picks up to <see cref="NinjaDelayedObjectiveSet.MaxPicks"/> random objectives from
    /// <paramref name="set"/> within the remaining difficulty budget, and returns the
    /// updated difficulty.
    /// </summary>
    private float AssignRandomSetObjectives(
        EntityUid mindId,
        MindComponent mind,
        AntagObjectiveSet set,
        float difficulty,
        float maxDifficulty)
    {
        for (var pick = 0; pick < set.MaxPicks && maxDifficulty > difficulty; pick++)
        {
            var remaining = maxDifficulty - difficulty;
            if (_objectives.GetRandomObjective(mindId, mind, set.Groups, remaining) is not { } objective)
                continue;

            _mind.AddObjective(mindId, mind, objective);
            difficulty += Comp<ObjectiveComponent>(objective).Difficulty;
        }

        return difficulty;
    }

    #endregion
}
