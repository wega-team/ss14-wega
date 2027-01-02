namespace Content.Shared.Ninja.Components;

/// <summary>
/// Marker: this entity is a ninja jetpack.
/// When present on an entity with JetpackComponent, fuel consumption and CanEnable
/// are handled by SpaceNinja charge instead of GasTank.
/// </summary>
[RegisterComponent]
public sealed partial class NinjaJetpackComponent : Component;

/// <summary>
/// Raised when a marked jetpack wants to spend fuel. Handlers set UsedFuel.
/// </summary>
[ByRefEvent]
public record struct JetpackUseFuelEvent(EntityUid? User, float Amount, bool UsedFuel = false);

/// <summary>
/// Raised when enabling a marked jetpack. Handlers may set Cancelled.
/// </summary>
[ByRefEvent]
public record struct JetpackCanEnableEvent(bool Cancelled = false);
