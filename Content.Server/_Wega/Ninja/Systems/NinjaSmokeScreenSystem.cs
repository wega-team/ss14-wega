using Content.Server.Fluids.EntitySystems;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.FixedPoint;
using Content.Shared.Ninja.Components;
using Content.Shared.Popups;
using Content.Shared.Timing.Components;
using Content.Shared.Timing.Systems;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Prototypes;

namespace Content.Server.Ninja.Systems;

public sealed partial class NinjaSmokeScreenSystem : EntitySystem
{
    [Dependency] private NinjaCloakSystem _cloak = default!;
    [Dependency] private SpaceNinjaSystem _ninja = default!;
    [Dependency] private SmokeSystem _smoke = default!;
    [Dependency] private UseDelaySystem _useDelay = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    private const string SuitDisableDelayId = "suit_powers";
    private const float SmokeScreenCharge = 95f;
    private const float SmokeDuration = 6f;
    private const int SmokeSpreadAmount = 7;

    private static readonly EntProtoId SmokeProto = "NinjaSmoke";

    /// <summary>
    /// Smoke reagents indexed by <see cref="SpiderOSComponent.SuitColor"/> (0 = red, 1 = blue, 2 = green).
    /// </summary>
    private static readonly ProtoId<ReagentPrototype>[] SuitSmokeReagents =
    {
        "NinjaSmokeRed",
        "NinjaSmokeBlue",
        "NinjaSmokeGreen",
    };

    private static readonly SoundSpecifier SmokeSound =
        new SoundPathSpecifier("/Audio/Items/smoke_grenade_smoke.ogg");

    #region Ability

    [SubscribeLocalEvent]
    private void OnSmokeScreen(Entity<NinjaSuitComponent> ent, ref NinjaSmokeScreenEvent args)
    {
        var user = args.Performer;
        if (_cloak.TryRevealCloak(user))
            return;

        args.Handled = true;
        if (TryComp<UseDelayComponent>(ent, out var delay) &&
            _useDelay.IsDelayed((ent, delay), SuitDisableDelayId))
            return;

        if (!_ninja.TryUseCharge(user, SmokeScreenCharge))
        {
            _popup.PopupEntity(Loc.GetString("ninja-no-power"), user, user);
            return;
        }

        var smokeEnt = SpawnAtPosition(SmokeProto, Transform(user).Coordinates);
        _smoke.StartSmoke(smokeEnt, BuildSmokeSolution(ent), SmokeDuration, SmokeSpreadAmount);

        _audio.PlayPvs(SmokeSound, user);
    }

    /// <summary>
    /// Builds the smoke's reagent payload, picking the colour-matched reagent based on
    /// the ninja's current suit colour. Returns an empty solution if the suit has no
    /// <see cref="SpiderOSComponent"/>.
    /// </summary>
    private Solution BuildSmokeSolution(Entity<NinjaSuitComponent> ent)
    {
        var solution = new Solution();
        if (!TryComp<SpiderOSComponent>(ent, out var spiderOS))
            return solution;

        var idx = Math.Clamp((int) spiderOS.SuitColor, 0, SuitSmokeReagents.Length - 1);
        solution.AddReagent(SuitSmokeReagents[idx], FixedPoint2.New(1));

        return solution;
    }

    #endregion
}
