namespace Content.Shared.Grab.Events;

/// <summary>
/// Raised directed on the grabber entity when a grab is initiated.
/// <see cref="EntityUid"/> of the grabber is the entity the event was raised on.
/// </summary>
[ByRefEvent]
public record struct GrabStartedEvent(EntityUid Victim);

/// <summary>
/// Raised directed on the victim when the grab phase changes.
/// Handlers can react to specific phases (e.g. phase 3 = strangulation).
/// </summary>
[ByRefEvent]
public record struct GrabPhaseEscalatedEvent(EntityUid Grabber, EntityUid Victim, int NewPhase);

/// <summary>
/// Raised directed on the victim when the grab is released.
/// </summary>
[ByRefEvent]
public record struct GrabReleasedEvent(EntityUid Grabber, EntityUid Victim);
