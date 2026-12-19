using Content.Shared.Stealth.Components;

namespace Content.Shared.Stealth;

public abstract partial class StealthSystem
{
    /// <summary>
    /// Configures a stealth provider so that its visibility changes based on movement,
    /// using the specified passive and movement rates.
    /// </summary>
    public void SetMovementVisibility(
        EntityUid uid,
        float passiveVisibilityRate,
        float movementVisibilityRate,
        StealthComponent? component = null)
    {
        if (!Resolve(uid, ref component))
            return;

        component.Data.ChangeOnMovement = true;
        component.Data.PassiveVisibilityRate = passiveVisibilityRate;
        component.Data.MovementVisibilityRate = movementVisibilityRate;
        Dirty(uid, component);
        RefreshStealth(uid);
    }

    /// <summary>
    /// Configures a stealth provider to use a fixed visibility, with no movement-based changes.
    /// </summary>
    public void SetFixedVisibility(EntityUid uid, float visibility, StealthComponent? component = null)
    {
        if (!Resolve(uid, ref component))
            return;

        component.Data.ChangeOnMovement = false;
        component.Data.Visibility = visibility;
        Dirty(uid, component);
        RefreshStealth(uid);
    }
}
