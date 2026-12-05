using FileBox.Services;
using Xunit.Abstractions;

namespace FileBox.Tests;

public sealed class ShelfPlacementCalculatorTests
{
    private readonly ITestOutputHelper _output;

    public ShelfPlacementCalculatorTests(ITestOutputHelper output)
    {
        _output = output;
    }

    public static IEnumerable<object[]> StandardPlacementCases()
    {
        yield return new object[] { 96u, 1.0, 402, 520, 1126, 220, 1528, 740 };
        yield return new object[] { 96u, 1.0, 44, 104, 1484, 428, 1528, 532 };
        yield return new object[] { 120u, 1.25, 503, 650, 1023, 155, 1526, 805 };
        yield return new object[] { 144u, 1.5, 603, 780, 921, 90, 1524, 870 };
        yield return new object[] { 120u, 1.25, 55, 130, 1471, 415, 1526, 545 };
        yield return new object[] { 144u, 1.5, 66, 156, 1458, 402, 1524, 558 };
    }

    public static IEnumerable<object[]> DpiAndMultiMonitorPlacementCases()
    {
        var monitors = new[]
        {
            (Name: "100%-primary", Left: 0, Top: 0, Right: 1920, Bottom: 1080, Dpi: 96u),
            (Name: "150%-primary", Left: 0, Top: 0, Right: 2560, Bottom: 1440, Dpi: 144u),
            (Name: "200%-high-density", Left: 0, Top: 0, Right: 3840, Bottom: 2160, Dpi: 192u),
            (Name: "left-monitor-negative-x", Left: -1920, Top: 0, Right: 0, Bottom: 1040, Dpi: 120u),
            (Name: "upper-monitor-negative-xy", Left: -1600, Top: -1200, Right: 320, Bottom: -200, Dpi: 144u),
            (Name: "right-monitor-mixed-desktop", Left: 1920, Top: -200, Right: 4480, Bottom: 1240, Dpi: 192u)
        };

        foreach (var monitor in monitors)
        {
            foreach (var collapsed in new[] { false, true })
            {
                yield return
                [
                    monitor.Name,
                    monitor.Left,
                    monitor.Top,
                    monitor.Right,
                    monitor.Bottom,
                    monitor.Dpi,
                    collapsed
                ];
            }
        }
    }

    [Theory]
    [MemberData(nameof(StandardPlacementCases))]
    public void Calculate_UsesDipsAndKeepsWindowInsidePhysicalWorkArea(
        uint dpi,
        double expectedScale,
        int expectedWidth,
        int expectedHeight,
        int expectedLeft,
        int expectedTop,
        int expectedRight,
        int expectedBottom)
    {
        var collapsed = expectedHeight is 104 or 130 or 156;
        var placement = ShelfPlacementCalculator.Calculate(
            new PixelBounds(0, 0, 1536, 960),
            collapsed ? 44 : 402,
            collapsed ? 104 : 520,
            dpi);

        Assert.Equal(expectedScale, placement.Dpi / 96d, precision: 3);
        Assert.Equal(expectedWidth, placement.Width);
        Assert.Equal(expectedHeight, placement.Height);
        Assert.Equal(expectedLeft, placement.Left);
        Assert.Equal(expectedTop, placement.Top);
        Assert.Equal(expectedRight, placement.Right);
        Assert.Equal(expectedBottom, placement.Bottom);
        Assert.InRange(placement.Left, 0, 1536 - placement.Width);
        Assert.InRange(placement.Top, 0, 960 - placement.Height);
    }

    [Theory]
    [MemberData(nameof(DpiAndMultiMonitorPlacementCases))]
    public void Calculate_DpiAndMultiMonitorMatrix_KeepsPhysicalRectInsideWorkArea(
        string monitorName,
        int workLeft,
        int workTop,
        int workRight,
        int workBottom,
        uint dpi,
        bool collapsed)
    {
        var workArea = new PixelBounds(
            workLeft,
            workTop,
            workRight,
            workBottom);
        var desiredWidthDip = collapsed ? 44d : 402d;
        var desiredHeightDip = collapsed ? 104d : 520d;
        var placement = ShelfPlacementCalculator.Calculate(
            workArea,
            desiredWidthDip,
            desiredHeightDip,
            dpi);
        var marginPixels = (int)Math.Round(
            8 * (dpi / 96d),
            MidpointRounding.AwayFromZero);

        Assert.Equal(dpi, placement.Dpi);
        Assert.InRange(
            placement.Left,
            workArea.Left,
            workArea.Right - placement.Width);
        Assert.InRange(
            placement.Top,
            workArea.Top,
            workArea.Bottom - placement.Height);
        Assert.True(placement.Right <= workArea.Right);
        Assert.True(placement.Bottom <= workArea.Bottom);
        Assert.Equal(workArea.Right - marginPixels, placement.Right);
        Assert.Equal(
            workArea.Top + ((workArea.Height - placement.Height) / 2),
            placement.Top);
        Assert.True(placement.DipWidth > 0);
        Assert.True(placement.DipHeight > 0);

        _output.WriteLine(
            $"monitor={monitorName}; dpi={dpi}; scale={dpi / 96d:0.##}; " +
            $"state={(collapsed ? "collapsed" : "expanded")}; work=" +
            $"{workArea.Left},{workArea.Top},{workArea.Right},{workArea.Bottom}; " +
            $"rect={placement.Left},{placement.Top}," +
            $"{placement.Right},{placement.Bottom}");
    }

    [Fact]
    public void Calculate_HandlesPositiveMonitorOrigins()
    {
        var placement = ShelfPlacementCalculator.Calculate(
            new PixelBounds(1920, 0, 3840, 1440),
            402,
            520,
            120);

        Assert.InRange(placement.Left, 1920, 3840 - placement.Width);
        Assert.InRange(placement.Top, 0, 1440 - placement.Height);
        Assert.True(placement.Right <= 3840);
    }

    [Fact]
    public void FallbackPhysicalWorkArea_IsNotScaledTwice()
    {
        var placement = ShelfPlacementCalculator.CalculateWithFallback(
            monitorWorkArea: null,
            fallbackPhysicalWorkArea: new PixelBounds(0, 0, 1536, 960),
            desiredWidthDip: 402,
            desiredHeightDip: 520,
            dpi: 120);

        Assert.Equal(1023, placement.Left);
        Assert.Equal(1526, placement.Right);
        Assert.InRange(placement.Left, 0, 1536 - placement.Width);
    }

    [Fact]
    public void Calculate_ClampsOversizedWindowToSmallWorkArea()
    {
        var placement = ShelfPlacementCalculator.Calculate(
            new PixelBounds(0, 0, 320, 240),
            1000,
            1000,
            120);

        Assert.InRange(placement.Left, 0, 320 - placement.Width);
        Assert.InRange(placement.Top, 0, 240 - placement.Height);
        Assert.True(placement.Width <= 320);
        Assert.True(placement.Height <= 240);
    }

    [Fact]
    public void ReportStandardDpiMeasurements()
    {
        foreach (var dpi in new uint[] { 96, 120, 144 })
        {
            foreach (var collapsed in new[] { false, true })
            {
                var placement = ShelfPlacementCalculator.Calculate(
                    new PixelBounds(0, 0, 1536, 960),
                    collapsed ? 44 : 402,
                    collapsed ? 104 : 520,
                    dpi);
                _output.WriteLine(
                    $"dpi={dpi}; scale={dpi / 96d:0.##}; " +
                    $"state={(collapsed ? "collapsed" : "expanded")}; " +
                    $"rect={placement.Left},{placement.Top},{placement.Width},{placement.Height}; " +
                    $"bottomRight={placement.Right},{placement.Bottom}");
            }
        }
    }
}
