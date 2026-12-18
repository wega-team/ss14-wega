using Content.Shared.Genetics;
using Content.Shared.Stealth;
using Content.Shared.Stealth.Components;

namespace Content.Server.Genetics.System;

public sealed partial class ChameleonGenSystem : EntitySystem
{
    [Dependency] private StealthSystem _stealth = default!;

    [SubscribeLocalEvent]
    private void OnInit(Entity<ChameleonGenComponent> ent, ref ComponentInit args)
    {
        if (HasComp<CloakOfDarknessGenComponent>(ent))
            return;

        var stealth = EnsureComp<StealthComponent>(ent);
        _stealth.SetMovementVisibility(ent, -0.37f, 0.20f, stealth);
    }

    [SubscribeLocalEvent]
    private void OnShutdown(Entity<ChameleonGenComponent> ent, ref ComponentShutdown args)
    {
        if (!HasComp<CloakOfDarknessGenComponent>(ent) && HasComp<StealthComponent>(ent))
            RemComp<StealthComponent>(ent);
    }
}
