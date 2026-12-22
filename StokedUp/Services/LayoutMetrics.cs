namespace StokedUp.Services;

// All measurements are device-independent. Use the available width, not the device idiom.
public readonly record struct LayoutMetrics(
    double Logo, double Title, double Search, double Gutter, double TabFont, double TabHeight,
    bool ShortTabLabels)
{
    public static LayoutMetrics For(double width, double height, double fontScale = 1)
    {
        var shortWindow = height is > 0 and < 480;
        var scale = Math.Clamp((width - 320) / 480, 0, 1);
        var headerScale = shortWindow ? Math.Min(scale, 0.25) : scale;
        return new(
            Math.Round(40 + 44 * headerScale),
            Math.Round(18 + 14 * headerScale),
            Math.Round(Math.Clamp(width * 0.36, 140, 228)),
            Math.Round(6 + 12 * scale),
            Math.Round(12 + 5 * scale),
            shortWindow ? 48 : Math.Round(50 + 12 * scale),
            width < 320 * fontScale);
    }
}
