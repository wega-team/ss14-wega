namespace Content.Shared.Mining.Components;

[RegisterComponent]
public sealed partial class MiningServerComponent : Component
{
    [DataField("powerConsumption")]
    public float PowerConsumption = 1000f; // Вт

    [DataField("heatGeneration")]
    public float HeatGeneration = 0.15f; // Тепло в секунду

    [ViewVariables(VVAccess.ReadWrite)]
    public float ActualPowerConsumption => PowerConsumption * MiningStage;

    [ViewVariables(VVAccess.ReadWrite)]
    public float ActualHeatGeneration => HeatGeneration * MiningStage;

    public const int MinStage = 1;
    private int _miningStage = 1;

    [ViewVariables(VVAccess.ReadWrite)]
    public int MiningStage
    {
        get => _miningStage;
        set => _miningStage = Math.Max(value, MinStage);
    }

    [ViewVariables(VVAccess.ReadWrite)]
    public MiningMode Mode = MiningMode.Credits;

    [ViewVariables(VVAccess.ReadWrite)]
    public bool IsActive;

    [ViewVariables]
    public bool IsBroken;

    [ViewVariables]
    public float CurrentTemperature = 293.15f; // 20°C

    [DataField("minSafeTemperature")]
    public float MinSafeTemperature = 288.15f; // 15°C

    [DataField("coldDamageFactor")]
    public float ColdDamageFactor = 0.25f; // dmg/s per degree below min

    [DataField("maxSafeTemperature")]
    public float MaxSafeTemperature = 298.15f; // 25°C

    [DataField("heatDamageFactor")]
    public float HeatDamageFactor = 0.25f; // dmg/s per degree above max

    [DataField("thermalExchangeRate")]
    public float ThermalExchangeRate = 0.3f; // fraction of temp diff closed per second

    [DataField("brokenDamageThreshold")]
    public float BrokenDamageThreshold = 100f; // TotalDamage at which server breaks

    [DataField("ambientHeatTransfer")]
    public float AmbientHeatTransfer = 5000f; // multiplier when dumping heat into room air

    [DataField("creditsPerSecondPerStage")]
    public float CreditsPerStage = 0.35f; // ~500к за 2 часа для 50 серверов

    [ViewVariables(VVAccess.ReadWrite)]
    public float StoredCredits;

    [DataField("researchPerSecondPerStage")]
    public float ResearchPerStage = 0.17f; // ~250к за 2 часа

    [ViewVariables(VVAccess.ReadWrite)]
    public float StoredResearch;

    [DataField("batteryCapacity")]
    public float BatteryCapacity = 30000f; // joules — 10s at stage 3

    [DataField("batteryRechargeRate")]
    public float BatteryRechargeRate = 500f; // W — max charge rate

    [ViewVariables(VVAccess.ReadWrite)]
    public float BatteryCharge; // joules
}
public enum MiningMode : byte
{
    Credits,
    Research
}
