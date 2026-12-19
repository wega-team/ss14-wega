namespace Content.Shared.Weapons.Ranged.Components;

[RegisterComponent]
public sealed partial class StationaryGunComponent : Component
{
    [DataField]
    public bool RequirePower = true;

    [DataField]
    public bool RequireAnchored = true;

    [DataField]
    public TimeSpan PopupCooldown = TimeSpan.FromSeconds(2);

    [ViewVariables]
    public TimeSpan NextPopup;
}
