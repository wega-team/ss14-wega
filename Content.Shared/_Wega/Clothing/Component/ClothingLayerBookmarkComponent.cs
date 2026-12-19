namespace Content.Shared.Clothing.Components;

[RegisterComponent]
public sealed partial class ClothingLayerBookmarkComponent : Component
{
    [DataField(required: true)] public string Layer = default!;
}
