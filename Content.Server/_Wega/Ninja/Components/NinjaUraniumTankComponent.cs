using Robust.Shared.GameObjects;

namespace Content.Server.Ninja.Components;

/// <summary>
/// Tracks uranium sheets stored in the ninja suit's fuel tank for the adrenaline burst ability.
/// </summary>
[RegisterComponent]
public sealed partial class NinjaUraniumTankComponent : Component
{
    /// <summary>
    /// Current amount of uranium stored in the tank.
    /// </summary>
    [DataField]
    public int UraniumStored;

    /// <summary>
    /// Maximum amount of uranium the tank can hold.
    /// </summary>
    [DataField]
    public int UraniumMax = 30;

    /// <summary>
    /// Uranium consumed per adrenaline burst activation.
    /// </summary>
    [DataField]
    public int UraniumBurstCost = 15;
}
