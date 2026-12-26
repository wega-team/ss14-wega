using Content.Shared.Effects.Components;
using Content.Shared.Ninja.Components;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;

namespace Content.Server.Ninja.Systems;

public sealed partial class NinjaJetpackSystem : EntitySystem
{
    [Dependency] private SpaceNinjaSystem _ninja = default!;
    [Dependency] private SharedContainerSystem _container = default!;

    /// <summary>
    /// Jetpack particle prototypes indexed by <see cref="SpiderOSComponent.SuitColor"/>.
    /// </summary>
    private static readonly EntProtoId[] JetpackEffectPrototypes =
    {
        "NinjaJetpackEffectRed",
        "NinjaJetpackEffectBlue",
        "NinjaJetpackEffectGreen",
    };

    [SubscribeLocalEvent]
    private void OnJetpackCanEnable(Entity<NinjaJetpackComponent> ent, ref JetpackCanEnableEvent args)
    {
        if (!_container.TryGetContainingContainer((ent.Owner, null, null), out var container)
            || !_ninja.TryUseCharge(container.Owner, 0f))
            args.Cancelled = true;
    }

    [SubscribeLocalEvent]
    private void OnJetpackUseFuel(Entity<NinjaJetpackComponent> ent, ref JetpackUseFuelEvent args)
    {
        if (args.User == null)
        {
            args.UsedFuel = false;
            return;
        }

        args.UsedFuel = _ninja.TryUseCharge(args.User.Value, args.Amount);
    }

    public void UpdateParticleColor(Entity<SpiderOSComponent?> ent)
    {
        if (!TryComp<ParticleEmitterComponent>(ent, out var emitter))
            return;

        if (!Resolve(ent, ref ent.Comp))
            return;

        var idx = Math.Clamp((int)ent.Comp.SuitColor, 0, JetpackEffectPrototypes.Length - 1);
        var proto = JetpackEffectPrototypes[idx];
        if (emitter.EffectPrototype == proto)
            return;

        emitter.EffectPrototype = proto;
        Dirty(ent.Owner, emitter);
    }
}
