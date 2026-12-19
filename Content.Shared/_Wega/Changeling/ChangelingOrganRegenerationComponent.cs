using Content.Shared.Actions;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;

namespace Content.Shared.Changeling.Components;

[RegisterComponent, NetworkedComponent]
public sealed partial class ChangelingOrganRegenerationComponent : Component
{
    /// <summary>
    /// The popup to display when the action is used.
    /// </summary>
    [DataField]
    public LocId ActivatedPopup = "changeling-organ-regeneration-doafter";

    /// <summary>
    /// The sound to play when the ability is successfully used.
    /// </summary>
    [DataField]
    public SoundSpecifier ActivatedSound = new SoundPathSpecifier("/Audio/Effects/gib1.ogg");
}

public sealed partial class ChangelingOrganRegenerationActionEvent : InstantActionEvent;
