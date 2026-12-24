using Content.Shared.Damage;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared.HangedMan;

/// <summary>
/// Applied to a mob while it is wearing the noose. It cannot move or be pulled,
/// takes asphyxiation damage over time, stands slightly taller and sways.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class HangedManVictimComponent : Component
{
    [DataField]
    public EntityUid? HangedBy;

    /// <summary>
    /// Damage applied every <see cref="DamageInterval"/>.
    /// </summary>
    [DataField]
    public DamageSpecifier Damage = new() { DamageDict = { { "Asphyxiation", 10 } } };

    /// <summary>
    /// How often <see cref="Damage"/> is applied.
    /// </summary>
    [DataField]
    public TimeSpan DamageInterval = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Next time damage will be applied.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextDamage;

    /// <summary>
    /// Maximum sway angle in degrees (client side visual only).
    /// </summary>
    [DataField, AutoNetworkedField]
    public float SwayAngle = 4f;

    /// <summary>
    /// Sway speed in radians per second (client side visual only).
    /// </summary>
    [DataField, AutoNetworkedField]
    public float SwaySpeed = 2.5f;
}
