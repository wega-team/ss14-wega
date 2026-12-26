namespace Content.Server.Ninja.Components;

/// <summary>
/// Added to a ninja while they have a remote shuttle console open.
/// Removed (along with IgnoreUIRangeComponent) once the console UI closes.
/// </summary>
[RegisterComponent]
public sealed partial class NinjaShuttleConsoleSessionComponent : Component
{
    /// <summary>
    /// The shuttle console entity whose UI this session is attached to.
    /// Checked every Update; if the UI is closed, the session is removed.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public EntityUid ConsoleUid;
}
