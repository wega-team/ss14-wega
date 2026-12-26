namespace Content.Shared._Wega.NinjaVisor;

/// <summary>
/// Marker + tint config for the ninja visor. Mode cycling is handled by
/// <see cref="Content.Shared.Modes.ModeSwitcherComponent"/>; this component supplies
/// <see cref="NightVisionColor"/> which is applied to the night-vision HUD when the
/// visor is in night-vision mode.
/// </summary>
[RegisterComponent]
public sealed partial class NinjaVisorComponent : Component
{
    [DataField]
    public Color NightVisionColor = Color.FromHex("#00FF33");
}
