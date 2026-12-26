namespace Content.Server.Ninja.Components;

/// <summary>
/// Tracks phase-cloak heat on the ninja suit.
/// Heat builds while cloaked (causing sparks) and passively cools when uncloaked.
/// </summary>
[RegisterComponent]
public sealed partial class NinjaCloakHeatComponent : Component
{
    /// <summary>
    /// Starting spark probability when the suit cools down to its minimum.
    /// </summary>
    public const float MinChance = 0.02f;

    /// <summary>
    /// Cap on spark probability. Heat buildup stops here.
    /// </summary>
    public const float MaxChance = 0.50f;

    /// <summary>
    /// Spark probability gained per second while cloaked (~4 min from <see cref="MinChance"/> to <see cref="MaxChance"/>).
    /// </summary>
    public const float HeatRate = 0.002f;

    /// <summary>
    /// Spark probability lost per second while uncloaked (~1.5 min to cool from max back to min).
    /// </summary>
    public const float CoolRate = 0.005f;

    /// <summary>
    /// Seconds between spark roll attempts while cloaked.
    /// </summary>
    public const float SparkCheckInterval = 3f;

    /// <summary>
    /// Current probability (0..1) that a spark is rolled on each <see cref="SparkCheckInterval"/> tick.
    /// </summary>
    [DataField]
    public float SparkChance = MinChance;

    /// <summary>
    /// True while the suit's phase cloak is active; drives heat buildup in
    /// <c>NinjaCloakSystem.Update</c> and the "thermostat" examine line.
    /// </summary>
    [DataField]
    public bool IsCloaked;

    /// <summary>
    /// Accumulated seconds since the last spark roll. Reset to 0 on each roll and when
    /// the cloak is turned off.
    /// </summary>
    public float SparkTimer;
}
