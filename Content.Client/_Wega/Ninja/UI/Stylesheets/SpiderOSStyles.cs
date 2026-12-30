using Content.Client.Resources;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;

namespace Content.Client._Wega.Ninja.UI.Stylesheets;

/// <summary>
/// Green-theme styles for the SpiderOS window, matching the palette of
/// <see cref="SpiderOSWindow"/>. Also holds the per-column palette
/// (Ghost / Snake / Steel) so the window code stays free of raw hex colors.
/// </summary>
public sealed class SpiderOSStyles
{
    #region Palette

    // Shared UI accents
    public static readonly Color AccentColor = Color.FromHex("#00FF88");
    public static readonly Color AccentDimColor = Color.FromHex("#00AA55");
    public static readonly Color TextColor = Color.FromHex("#88BB88");
    public static readonly Color DisabledColor = Color.FromHex("#4A6A4A");

    // Column palettes — Ghost (blue), Snake (green), Steel (red)
    public static readonly Color GhostBg = Color.FromHex("#0D1B2B");
    public static readonly Color SnakeBg = Color.FromHex("#0D1C0D");
    public static readonly Color SteelBg = Color.FromHex("#1E0D0D");

    public static readonly Color GhostAccent = Color.FromHex("#6090D8");
    public static readonly Color SnakeAccent = Color.FromHex("#50B050");
    public static readonly Color SteelAccent = Color.FromHex("#C04040");

    public static readonly Color GhostHdr = Color.FromHex("#1A3050");
    public static readonly Color SnakeHdr = Color.FromHex("#193519");
    public static readonly Color SteelHdr = Color.FromHex("#351515");

    public static readonly Color UnselBorder = Color.FromHex("#1E2A1E");

    public static readonly Color[] ColBg = [GhostBg, SnakeBg, SteelBg];
    public static readonly Color[] ColHdr = [GhostHdr, SnakeHdr, SteelHdr];
    public static readonly Color[] ColAccent = [GhostAccent, SnakeAccent, SteelAccent];

    #endregion

    public const string StyleClassButtonGreen = "SpiderOSButtonGreen";
    public const string StyleClassOptionButton = "SpiderOSOptionButton";

    private readonly IResourceCache _resCache;

    public SpiderOSStyles(IResourceCache resCache)
    {
        _resCache = resCache;
    }

    private static StyleBoxFlat CreateStyleBox(Color backgroundColor, Color borderColor,
        Thickness borderThickness, Thickness? contentMargin = null)
    {
        var style = new StyleBoxFlat
        {
            BackgroundColor = backgroundColor,
            BorderColor = borderColor,
            BorderThickness = borderThickness
        };

        if (contentMargin.HasValue)
        {
            style.ContentMarginLeftOverride = contentMargin.Value.Left;
            style.ContentMarginRightOverride = contentMargin.Value.Right;
            style.ContentMarginTopOverride = contentMargin.Value.Top;
            style.ContentMarginBottomOverride = contentMargin.Value.Bottom;
        }

        return style;
    }

    public StyleBox GetWindowHeaderStyle() => CreateStyleBox(
        Color.FromHex("#0C1A0C"),
        AccentColor,
        new Thickness(0, 0, 0, 2));

    public StyleBox GetWindowPanelStyle() => CreateStyleBox(
        Color.FromHex("#080E08"),
        AccentDimColor,
        new Thickness(1));

    public StyleBox GetButtonStyle() => CreateStyleBox(
        Color.FromHex("#0C1A0C"),
        AccentColor,
        new Thickness(1),
        new Thickness(8, 4, 8, 4));

    public StyleBox GetOptionButtonStyle() => CreateStyleBox(
        Color.FromHex("#0A140A"),
        AccentColor,
        new Thickness(1),
        new Thickness(6, 3, 6, 3));

    public StyleBox GetPopupBackgroundStyle() => CreateStyleBox(
        Color.FromHex("#0A140A"),
        AccentColor,
        new Thickness(1));

    public Font GetBoldFont(int size = 12) => _resCache.GetFont(new[]
    {
        "/Fonts/NotoSans/NotoSans-Bold.ttf",
        "/Fonts/NotoSans/NotoSansSymbols-Regular.ttf",
        "/Fonts/NotoSans/NotoSansSymbols2-Regular.ttf"
    }, size);

    public Font GetRegularFont(int size = 12) => _resCache.GetFont(new[]
    {
        "/Fonts/NotoSans/NotoSans-Regular.ttf",
        "/Fonts/NotoSans/NotoSansSymbols-Regular.ttf",
        "/Fonts/NotoSans/NotoSansSymbols2-Regular.ttf"
    }, size);

    public static StyleRule CreateWindowHeaderRule(StyleBox headerStyle)
    {
        return new StyleRule(
            new SelectorElement(typeof(PanelContainer), new[] { DefaultWindow.StyleClassWindowHeader }, null, null),
            new[]
            {
                new StyleProperty(PanelContainer.StylePropertyPanel, headerStyle)
            });
    }

    public static StyleRule CreateWindowPanelRule(StyleBox panelStyle)
    {
        return new StyleRule(
            new SelectorElement(typeof(PanelContainer), new[] { DefaultWindow.StyleClassWindowPanel }, null, null),
            new[]
            {
                new StyleProperty(PanelContainer.StylePropertyPanel, panelStyle)
            });
    }

    public static StyleRule CreateWindowTitleRule(Font font, Color color)
    {
        return new StyleRule(
            new SelectorElement(typeof(Label), new[] { DefaultWindow.StyleClassWindowTitle }, null, null),
            new[]
            {
                new StyleProperty("font", font),
                new StyleProperty("font-color", color)
            });
    }

    public static StyleRule CreateButtonGreenRule(StyleBox buttonStyle, Font font, Color fontColor, Color disabledColor)
    {
        return new StyleRule(
            new SelectorElement(typeof(Button), new[] { StyleClassButtonGreen }, null, null),
            new[]
            {
                new StyleProperty("stylebox", buttonStyle),
                new StyleProperty("font-color", fontColor),
                new StyleProperty("font", font),
                new StyleProperty("font-color-disabled", disabledColor)
            });
    }

    public static StyleRule CreateOptionButtonRule(StyleBox optionStyle, Font font, Color fontColor, Color disabledColor)
    {
        return new StyleRule(
            new SelectorElement(typeof(OptionButton), new[] { StyleClassOptionButton }, null, null),
            new[]
            {
                new StyleProperty(ContainerButton.StylePropertyStyleBox, optionStyle),
                new StyleProperty("font", font),
                new StyleProperty("font-color", fontColor),
                new StyleProperty("font-color-disabled", disabledColor)
            });
    }

    public static StyleRule CreateOptionButtonBackgroundRule(StyleBox popupStyle)
    {
        return new StyleRule(
            new SelectorElement(typeof(PanelContainer), new[] { OptionButton.StyleClassOptionsBackground }, null, null),
            new[]
            {
                new StyleProperty(PanelContainer.StylePropertyPanel, popupStyle)
            });
    }
}
