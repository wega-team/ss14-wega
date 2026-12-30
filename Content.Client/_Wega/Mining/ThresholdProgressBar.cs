using Robust.Client.Graphics;
using Robust.Client.UserInterface.Controls;

namespace Content.Client._Wega.Mining;

public sealed class ThresholdProgressBar : ProgressBar
{
    public float[] Thresholds = Array.Empty<float>();
    public Color ThresholdColor = Color.White.WithAlpha(0.7f);

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        var range = MaxValue - MinValue;
        if (range <= 0)
            return;

        foreach (var threshold in Thresholds)
        {
            var fraction = Math.Clamp((threshold - MinValue) / range, 0f, 1f);
            var x = fraction * PixelWidth;

            handle.DrawRect(new UIBox2(x - 1, 0, x + 1, PixelHeight), ThresholdColor);
        }
    }
}
