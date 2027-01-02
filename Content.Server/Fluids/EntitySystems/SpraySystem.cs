using Content.Server.Chemistry.EntitySystems;
using Content.Server.Gravity;
using Content.Server.Popups;
using Content.Shared.CCVar;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Fluids;
using Content.Shared.Interaction;
using Robust.Server.GameObjects;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Configuration;
using Robust.Shared.Physics.Components;
using System.Numerics;
using Content.Shared.Fluids.EntitySystems;
using Content.Shared.Fluids.Components;
using Content.Shared.Timing.Systems;
using Robust.Server.Containers;
using Robust.Shared.Audio;
using Robust.Shared.Map;
// Corvax-Wega-Add-start
using Content.Shared.Item;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry;
using Robust.Shared.Prototypes;
using Content.Shared.FixedPoint;
using Content.Server.Chemistry.Components;
using Content.Shared.Vapor;
using Content.Server.Surgery; // Corvax-Wega-Surgery

// Corvax-Wega-Add-end

namespace Content.Server.Fluids.EntitySystems;

public sealed partial class SpraySystem : SharedSpraySystem
{
    [Dependency] private GravitySystem _gravity = default!;
    [Dependency] private PhysicsSystem _physics = default!;
    [Dependency] private UseDelaySystem _useDelay = default!;
    [Dependency] private PopupSystem _popupSystem = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedSolutionContainerSystem _solutionContainer = default!;
    [Dependency] private VaporSystem _vapor = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private ContainerSystem _container = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!; // Corvax-Wega-Add
    [Dependency] private IPrototypeManager _proto = default!; // Corvax-Wega-Add
    [Dependency] private ReactiveSystem _reactive = default!; // Corvax-Wega-Add
    [Dependency] private SterileSystem _sterile = default!; // Corvax-Wega-Surgery

    private float _gridImpulseMultiplier;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SprayComponent, AfterInteractEvent>(OnAfterInteract);
        SubscribeLocalEvent<SprayComponent, UserActivateInWorldEvent>(OnActivateInWorld);
        Subs.CVar(_cfg, CCVars.GridImpulseMultiplier, UpdateGridMassMultiplier, true);
    }

    private void OnActivateInWorld(Entity<SprayComponent> entity, ref UserActivateInWorldEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;

        var targetMapPos = _transform.GetMapCoordinates(Transform(args.Target));

        Spray(entity, targetMapPos, args.User);
    }

    private void UpdateGridMassMultiplier(float value)
    {
        _gridImpulseMultiplier = value;
    }

    private void OnAfterInteract(Entity<SprayComponent> entity, ref AfterInteractEvent args)
    {
        if (args.Handled)
            return;

        // Corvax-Wega-Add-start
        if (args.Target == args.User)
        {
            SpraySelf(entity, args.User);
            args.Handled = true;
            return;
        }
        // Corvax-Wega-Add-end

        // Corvax-Wega-Surgery-start
        if (args.Target != null && HasComp<ItemComponent>(args.Target) && _solutionContainer.TryGetSolution(entity.Owner, entity.Comp.Solution, out _, out var solution)
            && Transform(entity).ParentUid != Transform(args.Target.Value).ParentUid) // Spray can't hand interact
        {
            _sterile.ApplySterilityFromSolution(args.Target.Value, solution, entity.Comp.TransferAmount.Float());
        }
        // Corvax-Wega-Surgery-end

        args.Handled = true;

        var clickPos = _transform.ToMapCoordinates(args.ClickLocation);

        Spray(entity, clickPos, args.User);
    }

    // Corvax-Wega-Add-start
    private void SpraySelf(Entity<SprayComponent> entity, EntityUid user)
    {
        if (!_solutionContainer.TryGetSolution(entity.Owner, entity.Comp.Solution, out var soln, out var solution))
            return;

        var ev = new SprayAttemptEvent(user);
        RaiseLocalEvent(entity, ref ev);
        if (ev.Cancelled)
        {
            if (ev.CancelPopupMessage != null)
                _popupSystem.PopupEntity(Loc.GetString(ev.CancelPopupMessage), entity.Owner, user);
            return;
        }

        if (_useDelay.IsDelayed((entity, null)))
            return;

        if (solution.Volume <= 0)
        {
            _popupSystem.PopupEntity(Loc.GetString(entity.Comp.SprayEmptyPopupMessage, ("entity", entity)), entity.Owner, user);
            return;
        }

        var selfAmount = entity.Comp.TransferAmount; // Corvax-Wega-Medstuff-Edit
        var selfSolution = _solutionContainer.SplitSolution(soln.Value, selfAmount);

        if (selfSolution.Volume <= FixedPoint2.Zero)
            return;

        CreateSelfVapor(entity, user, selfSolution);

        _audio.PlayPvs(entity.Comp.SpraySound, entity, entity.Comp.SpraySound.Params.WithVariation(0.125f));
        _popupSystem.PopupEntity(Loc.GetString("spray-self-message", ("user", user)), user, user);

        _useDelay.TryResetDelay(entity.Owner);
    }

    private void CreateSelfVapor(Entity<SprayComponent> entity, EntityUid user, Solution selfSolution)
    {
        var userTransform = Transform(user);
        var userMapPos = _transform.GetMapCoordinates(userTransform);

        var vapor = Spawn(entity.Comp.SprayedPrototype, userMapPos);
        var vaporXform = Transform(vapor);

        if (TryComp(vapor, out AppearanceComponent? appearance))
        {
            _appearance.SetData(vapor, VaporVisuals.Color, selfSolution.GetColor(_proto).WithAlpha(0.5f), appearance);
            _appearance.SetData(vapor, VaporVisuals.State, true, appearance);
        }

        var vaporComponent = Comp<VaporComponent>(vapor);
        var ent = (vapor, vaporComponent);

        if (!TryComp<SolutionComponent>(vapor, out var vaporSolutionComp))
        {
            vaporSolutionComp = AddComp<SolutionComponent>(vapor);
            vaporSolutionComp.Solution.MaxVolume = 100;
        }

        _solutionContainer.ForceAddSolution((vapor, vaporSolutionComp), selfSolution);
        _reactive.DoEntityReaction(user, vaporSolutionComp.Solution, ReactionMethod.Touch);

        var target = userMapPos.Offset(new Vector2(0, 0.5f));
        var time = 0.5f / entity.Comp.SprayVelocity;

        _vapor.Start(ent, vaporXform, new Vector2(0, 0.5f), entity.Comp.SprayVelocity * 0.5f, target, time, user);
    }
    // Corvax-Wega-Add-end

    public override void Spray(Entity<SprayComponent> entity, EntityUid? user = null)
    {
        var xform = Transform(entity);
        var throwing = xform.LocalRotation.ToWorldVec() * entity.Comp.SprayDistance;
        var direction = xform.Coordinates.Offset(throwing);

        Spray(entity, _transform.ToMapCoordinates(direction), user);
    }

    public override void Spray(Entity<SprayComponent> entity, MapCoordinates mapcoord, EntityUid? user = null)
    {
        if (!_solutionContainer.TryGetSolution(entity.Owner, entity.Comp.Solution, out var soln, out var solution))
            return;

        var ev = new SprayAttemptEvent(user);
        RaiseLocalEvent(entity, ref ev);
        if (ev.Cancelled)
        {
            if (ev.CancelPopupMessage != null && user != null)
                _popupSystem.PopupEntity(Loc.GetString(ev.CancelPopupMessage), entity.Owner, user.Value);
            return;
        }

        if (_useDelay.IsDelayed((entity, null)))
            return;

        if (solution.Volume <= 0)
        {
            if (user != null)
                _popupSystem.PopupEntity(Loc.GetString(entity.Comp.SprayEmptyPopupMessage, ("entity", entity)), entity.Owner, user.Value);
            return;
        }

        var sprayerXform = Transform(entity);

        var sprayerMapPos = _transform.GetMapCoordinates(sprayerXform);
        var clickMapPos = mapcoord;

        var diffPos = clickMapPos.Position - sprayerMapPos.Position;
        if (diffPos == Vector2.Zero || diffPos == Vector2Helpers.NaN)
            return;

        var diffNorm = diffPos.Normalized();
        var diffLength = diffPos.Length();

        if (diffLength > entity.Comp.SprayDistance)
        {
            diffLength = entity.Comp.SprayDistance;
        }

        var diffAngle = diffNorm.ToAngle();

        // Vectors to determine the spawn offset of the vapor clouds.
        var threeQuarters = diffNorm * 0.75f;
        var quarter = diffNorm * 0.25f;

        var amount = Math.Max(Math.Min((solution.Volume / entity.Comp.TransferAmount).Int(), entity.Comp.VaporAmount), 1);
        var spread = entity.Comp.VaporSpread / amount;

        var reactedEntities = new HashSet<EntityUid>(); // Corvax-Wega-Medstuff-Edit

        for (var i = 0; i < amount; i++)
        {
            var rotation = new Angle(diffAngle + Angle.FromDegrees(spread * i) -
                                     Angle.FromDegrees(spread * (amount - 1) / 2));

            // Calculate the destination for the vapor cloud. Limit to the maximum spray distance.
            var target = sprayerMapPos
                .Offset((diffNorm + rotation.ToVec()).Normalized() * diffLength + quarter);

            var distance = (target.Position - sprayerMapPos.Position).Length();
            if (distance > entity.Comp.SprayDistance)
                target = sprayerMapPos.Offset(diffNorm * entity.Comp.SprayDistance);

            var adjustedSolutionAmount = entity.Comp.TransferAmount / entity.Comp.VaporAmount;

            // Spawn the vapor cloud onto the grid/map the user is present on. Offset the start position based on how far the target destination is.
            var vaporPos = sprayerMapPos.Offset(distance < 1 ? quarter : threeQuarters);
            var vapor = Spawn(entity.Comp.SprayedPrototype, vaporPos);
            var vaporXform = Transform(vapor);

            _transform.SetWorldRotation(vaporXform, rotation);

            _vapor.TryAddSolution(vapor, soln.Value, adjustedSolutionAmount);

            // impulse direction is defined in world-coordinates, not local coordinates
            var impulseDirection = rotation.ToVec();
            var time = diffLength / entity.Comp.SprayVelocity;

            _vapor.Start(vapor, vaporXform, impulseDirection * diffLength, entity.Comp.SprayVelocity, target,time, user, reactedEntities); // Corvax-Wega-Medstuff-Edit

            var thingGettingPushed = entity.Owner;
            if (_container.TryGetOuterContainer(entity, sprayerXform, out var container))
                thingGettingPushed = container.Owner;

            if (TryComp<PhysicsComponent>(thingGettingPushed, out var body))
            {
                if (_gravity.IsWeightless(thingGettingPushed))
                {
                    // push back the player
                    _physics.ApplyLinearImpulse(thingGettingPushed, -impulseDirection * entity.Comp.PushbackAmount, body: body);
                }
                else
                {
                    // push back the grid the player is standing on
                    var userTransform = Transform(thingGettingPushed);
                    if (userTransform.GridUid == userTransform.ParentUid)
                    {
                        // apply both linear and angular momentum depending on the player position
                        // multiply by a cvar because grid mass is currently extremely small compared to all other masses
                        _physics.ApplyLinearImpulse(userTransform.GridUid.Value, -impulseDirection * _gridImpulseMultiplier * entity.Comp.PushbackAmount, userTransform.LocalPosition);
                    }
                }
            }
        }

        var audioParams = entity.Comp.SpraySound?.Params ?? AudioParams.Default;
        audioParams = audioParams.WithVariation(0.125f);
        _audio.PlayPvs(entity.Comp.SpraySound, entity, audioParams);

        _useDelay.TryResetDelay(entity.Owner);
    }
}
