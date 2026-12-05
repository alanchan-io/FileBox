namespace FileBox.Services;

public readonly record struct PixelBounds(
    int Left,
    int Top,
    int Right,
    int Bottom)
{
    public int Width => Math.Max(0, Right - Left);

    public int Height => Math.Max(0, Bottom - Top);
}

public sealed record ShelfPlacement(
    int Left,
    int Top,
    int Width,
    int Height,
    double DipWidth,
    double DipHeight,
    uint Dpi)
{
    public int Right => Left + Width;

    public int Bottom => Top + Height;
}

public static class ShelfPlacementCalculator
{
    public static ShelfPlacement CalculateWithFallback(
        PixelBounds? monitorWorkArea,
        PixelBounds fallbackPhysicalWorkArea,
        double desiredWidthDip,
        double desiredHeightDip,
        uint dpi,
        double edgeMarginDip = 8)
    {
        return Calculate(
            monitorWorkArea ?? fallbackPhysicalWorkArea,
            desiredWidthDip,
            desiredHeightDip,
            dpi,
            edgeMarginDip);
    }

    public static ShelfPlacement Calculate(
        PixelBounds workArea,
        double desiredWidthDip,
        double desiredHeightDip,
        uint dpi,
        double edgeMarginDip = 8)
    {
        if (workArea.Width <= 0 || workArea.Height <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(workArea),
                "工作區必須有正數寬高。");
        }

        if (desiredWidthDip <= 0 || desiredHeightDip <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(desiredWidthDip),
                "視窗尺寸必須大於零。");
        }

        var effectiveDpi = dpi == 0 ? 96u : dpi;
        var scale = effectiveDpi / 96d;
        var marginPixels = (int)Math.Round(
            Math.Max(0, edgeMarginDip) * scale,
            MidpointRounding.AwayFromZero);
        var availableWidthDip = Math.Max(
            1,
            (workArea.Width - marginPixels * 2) / scale);
        var availableHeightDip = Math.Max(
            1,
            (workArea.Height - marginPixels * 2) / scale);
        var widthDip = Math.Min(desiredWidthDip, availableWidthDip);
        var heightDip = Math.Min(desiredHeightDip, availableHeightDip);
        var widthPixels = Math.Max(
            1,
            (int)Math.Round(widthDip * scale, MidpointRounding.AwayFromZero));
        var heightPixels = Math.Max(
            1,
            (int)Math.Round(heightDip * scale, MidpointRounding.AwayFromZero));
        widthPixels = Math.Min(widthPixels, workArea.Width);
        heightPixels = Math.Min(heightPixels, workArea.Height);

        var left = workArea.Right - widthPixels - marginPixels;
        var maxLeft = workArea.Right - widthPixels;
        left = Math.Clamp(left, workArea.Left, maxLeft);

        var top = workArea.Top + (workArea.Height - heightPixels) / 2;
        var maxTop = workArea.Bottom - heightPixels;
        top = Math.Clamp(top, workArea.Top, maxTop);

        return new ShelfPlacement(
            left,
            top,
            widthPixels,
            heightPixels,
            widthPixels / scale,
            heightPixels / scale,
            effectiveDpi);
    }
}
