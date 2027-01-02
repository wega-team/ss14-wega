using Content.Client.Power.EntitySystems;
using Content.Client.Resources;
using Content.Client.UserInterface.Systems.Hotbar.Widgets;
using Content.Shared.Ninja.Components;
using Content.Shared.PowerCell;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Shared.Enums;
using Robust.Shared.Timing;
using Robust.Shared.Utility;
using System.Numerics;
using Content.Shared.Ninja;

namespace Content.Client._Wega.Ninja.UI;

public sealed partial class NinjaEnergyDisplayOverlay : Overlay
{
    [Dependency] private IEntityManager _entMan = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IGameTiming _gameTiming = default!;
    [Dependency] private IResourceCache _resourceCache = default!;
    [Dependency] private IUserInterfaceManager _uiManager = default!;

    private readonly SpriteSystem _sprite;
    private readonly PowerCellSystem _powerCell;
    private readonly BatterySystem _battery;

    public override OverlaySpace Space => OverlaySpace.ScreenSpace;

    private const string RsiPath = "/Textures/_Wega/Interface/display_ninja";
    private const float DisplaySize = 130f;
    private const float WarningThreshold = 0.15f;
    private const float HotbarMargin = 8f;

    private readonly Dictionary<string, SpriteSpecifier> _specCache = new();
    private readonly Font _font;

    public NinjaEnergyDisplayOverlay()
    {
        IoCManager.InjectDependencies(this);
        ZIndex = 10;

        _sprite = _entMan.System<SpriteSystem>();
        _powerCell = _entMan.System<PowerCellSystem>();
        _battery = _entMan.System<BatterySystem>();

        _font = _resourceCache.GetFont("/Fonts/NotoSans/NotoSans-Regular.ttf", 16);
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var localEnt = _player.LocalEntity;
        if (localEnt == null)
            return;

        if (!_entMan.TryGetComponent<SpaceNinjaComponent>(localEnt.Value, out var ninja) || ninja.Suit == null)
            return;

        if (!_entMan.TryGetComponent<SpiderOSComponent>(ninja.Suit.Value, out var spiderOS) || !spiderOS.IsActivated)
            return;

        if (!_powerCell.TryGetBatteryFromSlot(ninja.Suit.Value, out var battery))
            return;

        var (charge, maxCharge) = _battery.GetCharge(battery.Value.Owner);
        var pct = maxCharge > 0f ? charge / maxCharge : 0f;
        var isWarning = pct <= WarningThreshold;

        var colorStr = spiderOS.SuitColor switch
        {
            NinjaSuitColor.Red => "red",
            NinjaSuitColor.Blue => "blue",
            _ => "green",
        };
        var stateName = isWarning
            ? $"ninja_energy_display_{colorStr}_warning"
            : $"ninja_energy_display_{colorStr}";

        var texture = _sprite.GetFrame(GetSpec(stateName), _gameTiming.CurTime);

        var handle = args.ScreenHandle;
        var bounds = args.ViewportBounds;
        var cx = (bounds.Left + bounds.Right) / 2f;

        var x = cx - DisplaySize / 2f;
        var y = GetHotbarTop(bounds.Bottom) - DisplaySize - HotbarMargin;

        handle.DrawTextureRect(texture, UIBox2.FromDimensions(x, y, DisplaySize, DisplaySize), Color.White);

        var chargeStr = $"{(int)charge}";
        var textWidth = MeasureTextWidth(chargeStr);

        handle.DrawString(_font,
            new Vector2(x + (DisplaySize - textWidth) / 2f, y + DisplaySize * 0.63f),
            chargeStr,
            Color.White);
    }

    private SpriteSpecifier GetSpec(string stateName)
    {
        if (_specCache.TryGetValue(stateName, out var spec))
            return spec;

        spec = new SpriteSpecifier.Rsi(new ResPath(RsiPath), stateName);
        _specCache[stateName] = spec;
        return spec;
    }

    private float MeasureTextWidth(string text)
    {
        var width = 0f;
        foreach (var rune in text.EnumerateRunes())
        {
            width += _font.GetCharMetrics(rune, 1f)?.Advance ?? 0;
        }

        return width;
    }

    /// <summary>
    /// Returns the physical-pixel Y of the top of the hands hotbar, so HUD elements can be placed
    /// above it. Falls back to the given screen bottom when the hotbar isn't present.
    /// </summary>
    private float GetHotbarTop(float fallbackBottom)
    {
        var hotbar = _uiManager.GetActiveUIWidgetOrNull<HotbarGui>();
        if (hotbar?.HandContainer is { } hands && hands.VisibleInTree)
            return hands.GlobalPixelPosition.Y;

        return fallbackBottom;
    }
}
