using Content.Shared.Surgery.Components;

namespace Content.Shared.Surgery;

public abstract partial class SharedSurgerySystem : EntitySystem
{
    /// <summary>
    /// Adds internal damage to <paramref name="target"/>.
    /// </summary>
    public virtual bool TryAddInternalDamage(
        EntityUid target,
        string damageId,
        OperatedComponent? component = null,
        string? bodyPart = null)
        => false;

    /// <summary>
    /// Removes all internal damage of <paramref name="category"/>.
    /// </summary>
    public virtual bool TryRemoveInternalDamage(
        EntityUid target,
        DamageCategory category,
        OperatedComponent? component = null)
        => false;

    /// <summary>
    /// Removes a specific internal damage from a specific body part.
    /// </summary>
    public virtual bool TryRemoveInternalDamage(
        EntityUid target,
        string damageId,
        string bodyPart,
        OperatedComponent? component = null)
        => false;

    /// <summary>
    /// Removes a specific internal damage from all body parts.
    /// </summary>
    public virtual bool TryRemoveInternalDamage(
        EntityUid target,
        string damageId,
        OperatedComponent? component = null)
        => false;

    /// <summary>
    /// Regenerates missing limbs on <paramref name="ent"/>.
    /// </summary>
    public virtual void RegenerateMissingLimbs(Entity<OperatedComponent> ent) { }
}
