namespace Content.Server.Ninja.Components;

/// <summary>
/// Tracks phase-cloak heat on the ninja suit.
/// Heat builds while cloaked and passively cools when uncloaked.
/// Once heat exceeds <see cref="SparkThreshold"/>, sparks are rolled
/// regardless of whether the cloak is active, with a probability
/// proportional to how far heat is above the threshold.
/// </summary>
[RegisterComponent]
public sealed partial class NinjaCloakHeatComponent : Component
{
    /// <summary>
    /// Heat value below which no sparks appear. Reached in ~4 minutes while cloaked.
    /// </summary>
    public const float SparkThreshold = 50f;

    /// <summary>
    /// Maximum heat value. At this heat the spark chance equals <see cref="MaxSparkChance"/>.
    /// </summary>
    public const float MaxHeat = 100f;

    /// <summary>
    /// Spark chance at <see cref="MaxHeat"/> (50%).
    /// </summary>
    public const float MaxSparkChance = 0.50f;

    /// <summary>
    /// Heat gained per second while cloaked (~4 min from 0 to <see cref="SparkThreshold"/>).
    /// </summary>
    public const float HeatRate = SparkThreshold / 240f;

    /// <summary>
    /// Heat lost per second while uncloaked.
    /// </summary>
    public const float CoolRate = SparkThreshold / 240f;

    /// <summary>
    /// Seconds between spark roll attempts while above <see cref="SparkThreshold"/>.
    /// </summary>
    public const float SparkCheckInterval = 3f;

    /// <summary>
    /// Current heat (0..<see cref="MaxHeat"/>).
    /// </summary>
    [DataField]
    public float Heat;

    /// <summary>
    /// True while the suit's phase cloak is active; drives heat buildup.
    /// </summary>
    [DataField]
    public bool IsCloaked;

    /// <summary>
    /// Accumulated seconds since the last spark roll. Reset to 0 on each roll
    /// and while heat is at or below <see cref="SparkThreshold"/>.
    /// </summary>
    public float SparkTimer;

    /// <summary>
    /// Probability of a spark on each roll: 0 at <see cref="SparkThreshold"/>,
    /// linear up to <see cref="MaxSparkChance"/> at <see cref="MaxHeat"/>.
    /// </summary>
    public float SparkChance
    {
        get
        {
            if (Heat <= SparkThreshold)
                return 0f;

            return (Heat - SparkThreshold) / (MaxHeat - SparkThreshold) * MaxSparkChance;
        }
    }
}
