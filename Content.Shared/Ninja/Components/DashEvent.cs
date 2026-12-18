using Content.Shared.Actions;
using Robust.Shared.Map;

namespace Content.Shared.Ninja.Components;

public sealed partial class DashEvent : WorldTargetActionEvent;

/// <summary>
/// Raised on the katana after a successful dash, before Handled is set.
/// Origin is the user's map position before teleporting.
/// </summary>
[ByRefEvent]
public record struct AfterDashEvent(EntityUid User, MapCoordinates Origin, EntityCoordinates Destination);
