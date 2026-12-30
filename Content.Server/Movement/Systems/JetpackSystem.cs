using Content.Server.Atmos.EntitySystems;
using Content.Shared.Atmos.Components;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.Ninja.Components; // Corvax-Wega-Ninja
using Robust.Shared.Collections;
using Robust.Shared.Timing;

namespace Content.Server.Movement.Systems;

public sealed partial class JetpackSystem : SharedJetpackSystem
{
    [Dependency] private GasTankSystem _gasTank = default!;
    [Dependency] private IGameTiming _timing = default!;

    protected override bool CanEnable(Entity<JetpackComponent> ent)
    {
        return base.CanEnable(ent) &&
               TryComp<GasTankComponent>(ent.Owner, out var gasTank) &&
               !(gasTank.Air.TotalMoles < ent.Comp.MoleUsage);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var toDisable = new ValueList<Entity<JetpackComponent>>();
        var query = EntityQueryEnumerator<ActiveJetpackComponent, JetpackComponent>(); // Corvax-Wega-Ninja-Edit

        while (query.MoveNext(out var uid, out var active, out var comp/*, out var gasTankComp*/)) // Corvax-Wega-Ninja-Edit
        {
            if (_timing.CurTime < active.NextGasUsage)
                continue;

            // var gasTank = (uid, gasTankComp); // Corvax-Wega-Ninja-Edit
            active.NextGasUsage = _timing.CurTime + TimeSpan.FromSeconds(comp.GasUsageInterval);
            // Corvax-Wega-Ninja-Edit-start
            if (HasComp<NinjaJetpackComponent>(uid))
            {
                var ev = new JetpackUseFuelEvent(comp.JetpackUser, comp.MoleUsage);
                RaiseLocalEvent(uid, ref ev);

                if (!ev.UsedFuel)
                    toDisable.Add((uid, comp));
                continue;
            }


            if (!TryComp<GasTankComponent>(uid, out var gasTankComp))
            {
                toDisable.Add((uid, comp));
                continue;
            }

            var gasTank = (uid, gasTankComp);
            // Corvax-Wega-Ninja-Edit-end
            var usedAir = _gasTank.RemoveAir(gasTank, comp.MoleUsage);

            var usedEnoughAir =
                MathHelper.CloseTo(usedAir.TotalMoles, comp.MoleUsage, comp.MoleUsage / 100);

            if (!usedEnoughAir)
                toDisable.Add((uid, comp));

            _gasTank.UpdateUserInterface(gasTank);
        }

        foreach (var ent in toDisable)
        {
            SetEnabled(ent.AsNullable(), false);
        }
    }
}
