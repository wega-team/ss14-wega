using Content.Shared.Atmos.Components;
using Content.Shared.Atmos.EntitySystems;
using Content.Shared.Genetics;
using Robust.Shared.Random;

namespace Content.Server.Genetics.System;

public sealed partial class IncendiaryMitochondriaSystem : EntitySystem
{
    [Dependency] private FlammableSystem _flammable = default!;
    [Dependency] private IRobustRandom _random = default!;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<IncendiaryMitochondriaGenComponent>();
        while (query.MoveNext(out var uid, out var incendiaryMitochondria))
        {
            if (incendiaryMitochondria.NextTimeTick <= 0)
            {
                incendiaryMitochondria.NextTimeTick = 60;
                if (_random.Next(0, 100) < 50)
                {
                    if (!HasComp<FlammableComponent>(uid))
                        return;

                    _flammable.AdjustFireStacks(uid, 1f);
                    _flammable.Ignite(uid, uid);
                }
            }
            incendiaryMitochondria.NextTimeTick -= frameTime;
        }
    }
}
