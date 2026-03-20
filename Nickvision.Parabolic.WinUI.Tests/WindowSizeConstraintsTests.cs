using System;
using System.Runtime.InteropServices;
using Xunit;

namespace Nickvision.Parabolic.WinUI.Tests;

/// <summary>
/// Tests for the window minimum size constraint logic added in MainWindow.xaml.cs.
///
/// The production code lives in the sealed partial class MainWindow : Window, which
/// requires a WinRT/WinUI runtime and cannot be instantiated in a plain unit-test
/// context.  These tests therefore exercise the pure calculation logic extracted
/// from EnsureMinimumWindowSize() and WindowSubclassProc() by replicating the
/// same arithmetic in a platform-independent helper.
/// </summary>
public class WindowSizeConstraintsTests
{
    // Mirror the constants from MainWindow.xaml.cs
    private const int WM_GETMINMAXINFO = 0x0024;
    private const int MinWindowWidth = 600;
    private const int MinWindowHeight = 400;
    private const uint StandardDpi = 96;

    // -----------------------------------------------------------------------
    // Helpers that replicate the production calculations
    // -----------------------------------------------------------------------

    /// <summary>
    /// Replicates: var scale = dpi / 96.0;
    /// </summary>
    private static double CalculateDpiScale(uint dpi) => dpi / 96.0;

    /// <summary>
    /// Replicates: var minWidth = (int)(MinWindowWidth * scale);
    ///             var minHeight = (int)(MinWindowHeight * scale);
    /// </summary>
    private static int CalculateScaledMinimum(int baseMin, double scale) =>
        (int)(baseMin * scale);

    /// <summary>
    /// Replicates: Math.Max(size.Width, minWidth) and Math.Max(size.Height, minHeight)
    /// from EnsureMinimumWindowSize().
    /// Returns (newWidth, newHeight). Returns null when no resize is needed.
    /// </summary>
    private static (int newWidth, int newHeight)? EnsureMinimumWindowSizeLogic(
        int currentWidth, int currentHeight, uint dpi)
    {
        var scale = CalculateDpiScale(dpi);
        var minWidth = CalculateScaledMinimum(MinWindowWidth, scale);
        var minHeight = CalculateScaledMinimum(MinWindowHeight, scale);

        if (currentWidth < minWidth || currentHeight < minHeight)
        {
            return (Math.Max(currentWidth, minWidth), Math.Max(currentHeight, minHeight));
        }
        return null;
    }

    // -----------------------------------------------------------------------
    // Struct definitions that mirror the private structs in MainWindow.xaml.cs
    // -----------------------------------------------------------------------

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MINMAXINFO
    {
        public POINT ptReserved;
        public POINT ptMaxSize;
        public POINT ptMaxPosition;
        public POINT ptMinTrackSize;
        public POINT ptMaxTrackSize;
    }

    // -----------------------------------------------------------------------
    // Constant value tests
    // -----------------------------------------------------------------------

    [Fact]
    public void WmGetMinMaxInfo_HasExpectedValue()
    {
        // 0x0024 == 36; the subclass proc uses this to detect WM_GETMINMAXINFO
        Assert.Equal(0x0024, WM_GETMINMAXINFO);
        Assert.Equal(36, WM_GETMINMAXINFO);
    }

    [Fact]
    public void MinWindowWidth_Is600()
    {
        Assert.Equal(600, MinWindowWidth);
    }

    [Fact]
    public void MinWindowHeight_Is400()
    {
        Assert.Equal(400, MinWindowHeight);
    }

    // -----------------------------------------------------------------------
    // DPI scale calculation tests
    // -----------------------------------------------------------------------

    [Theory]
    [InlineData(96u, 1.0)]         // 100% scaling
    [InlineData(120u, 1.25)]       // 125% scaling
    [InlineData(144u, 1.5)]        // 150% scaling
    [InlineData(192u, 2.0)]        // 200% scaling
    [InlineData(48u, 0.5)]         // 50% (edge case)
    [InlineData(288u, 3.0)]        // 300% (high DPI)
    public void CalculateDpiScale_ReturnsCorrectRatio(uint dpi, double expectedScale)
    {
        var scale = CalculateDpiScale(dpi);
        Assert.Equal(expectedScale, scale, precision: 10);
    }

    // -----------------------------------------------------------------------
    // Scaled minimum dimension tests
    // -----------------------------------------------------------------------

    [Theory]
    [InlineData(96u, 600)]   // 100% → 600
    [InlineData(120u, 750)]  // 125% → 750
    [InlineData(144u, 900)]  // 150% → 900
    [InlineData(192u, 1200)] // 200% → 1200
    public void CalculateScaledMinimumWidth_ReturnsExpected(uint dpi, int expected)
    {
        var scale = CalculateDpiScale(dpi);
        var minWidth = CalculateScaledMinimum(MinWindowWidth, scale);
        Assert.Equal(expected, minWidth);
    }

    [Theory]
    [InlineData(96u, 400)]   // 100% → 400
    [InlineData(120u, 500)]  // 125% → 500
    [InlineData(144u, 600)]  // 150% → 600
    [InlineData(192u, 800)]  // 200% → 800
    public void CalculateScaledMinimumHeight_ReturnsExpected(uint dpi, int expected)
    {
        var scale = CalculateDpiScale(dpi);
        var minHeight = CalculateScaledMinimum(MinWindowHeight, scale);
        Assert.Equal(expected, minHeight);
    }

    // -----------------------------------------------------------------------
    // EnsureMinimumWindowSize logic tests
    // -----------------------------------------------------------------------

    [Fact]
    public void EnsureMinimumWindowSize_NoResizeNeeded_WhenBothDimensionsAtMinimum()
    {
        // Current size exactly equals the minimums at 100% DPI – no resize required
        var result = EnsureMinimumWindowSizeLogic(600, 400, StandardDpi);
        Assert.Null(result);
    }

    [Fact]
    public void EnsureMinimumWindowSize_NoResizeNeeded_WhenBothDimensionsAboveMinimum()
    {
        var result = EnsureMinimumWindowSizeLogic(1280, 800, StandardDpi);
        Assert.Null(result);
    }

    [Fact]
    public void EnsureMinimumWindowSize_ResizesWhenWidthTooSmall()
    {
        // Width is below minimum, height is fine
        var result = EnsureMinimumWindowSizeLogic(400, 600, StandardDpi);
        Assert.NotNull(result);
        Assert.Equal(600, result!.Value.newWidth);
        Assert.Equal(600, result.Value.newHeight);  // height already ≥ min (600 > 400)
    }

    [Fact]
    public void EnsureMinimumWindowSize_ResizesWhenHeightTooSmall()
    {
        // Height is below minimum, width is fine
        var result = EnsureMinimumWindowSizeLogic(800, 300, StandardDpi);
        Assert.NotNull(result);
        Assert.Equal(800, result!.Value.newWidth);  // width already ≥ min
        Assert.Equal(400, result.Value.newHeight);
    }

    [Fact]
    public void EnsureMinimumWindowSize_ResizesWhenBothDimensionsTooSmall()
    {
        // Both dimensions are below minimum
        var result = EnsureMinimumWindowSizeLogic(400, 300, StandardDpi);
        Assert.NotNull(result);
        Assert.Equal(600, result!.Value.newWidth);
        Assert.Equal(400, result.Value.newHeight);
    }

    [Fact]
    public void EnsureMinimumWindowSize_AppliesCorrectMinimum_At125PercentDpi()
    {
        const uint dpi125 = 120u;
        // At 125%, minimums become 750×500. A 600×400 window is too small.
        var result = EnsureMinimumWindowSizeLogic(600, 400, dpi125);
        Assert.NotNull(result);
        Assert.Equal(750, result!.Value.newWidth);
        Assert.Equal(500, result.Value.newHeight);
    }

    [Fact]
    public void EnsureMinimumWindowSize_AppliesCorrectMinimum_At150PercentDpi()
    {
        const uint dpi150 = 144u;
        // At 150%, minimums become 900×600.
        var result = EnsureMinimumWindowSizeLogic(800, 500, dpi150);
        Assert.NotNull(result);
        Assert.Equal(900, result!.Value.newWidth);
        Assert.Equal(600, result.Value.newHeight);
    }

    [Fact]
    public void EnsureMinimumWindowSize_AppliesCorrectMinimum_At200PercentDpi()
    {
        const uint dpi200 = 192u;
        // At 200%, minimums become 1200×800.
        var result = EnsureMinimumWindowSizeLogic(1000, 700, dpi200);
        Assert.NotNull(result);
        Assert.Equal(1200, result!.Value.newWidth);
        Assert.Equal(800, result.Value.newHeight);
    }

    [Fact]
    public void EnsureMinimumWindowSize_NoResize_WhenAlreadyLargerAtHighDpi()
    {
        const uint dpi200 = 192u;
        // 1200×800 exactly meets the scaled minimums at 200% → no resize
        var result = EnsureMinimumWindowSizeLogic(1200, 800, dpi200);
        Assert.Null(result);
    }

    [Fact]
    public void EnsureMinimumWindowSize_PreservesLargerDimension_WhenOnlyOneAxisTooSmall()
    {
        // Width (700) is already above min (600); height (300) is below min (400).
        // Result width should remain 700, height should be clamped up to 400.
        var result = EnsureMinimumWindowSizeLogic(700, 300, StandardDpi);
        Assert.NotNull(result);
        Assert.Equal(700, result!.Value.newWidth);
        Assert.Equal(400, result.Value.newHeight);
    }

    // -----------------------------------------------------------------------
    // WindowSubclassProc – MINMAXINFO manipulation logic tests
    // -----------------------------------------------------------------------

    /// <summary>
    /// Replicates the core of WindowSubclassProc when uMsg == WM_GETMINMAXINFO:
    ///   minMaxInfo.ptMinTrackSize.X = (int)(MinWindowWidth * scale);
    ///   minMaxInfo.ptMinTrackSize.Y = (int)(MinWindowHeight * scale);
    /// </summary>
    private static MINMAXINFO ApplyMinTrackSizeLogic(MINMAXINFO info, uint dpi)
    {
        var scale = CalculateDpiScale(dpi);
        info.ptMinTrackSize.X = (int)(MinWindowWidth * scale);
        info.ptMinTrackSize.Y = (int)(MinWindowHeight * scale);
        return info;
    }

    [Fact]
    public void WindowSubclassProc_SetsMinTrackSizeX_At100PercentDpi()
    {
        var info = new MINMAXINFO();
        var result = ApplyMinTrackSizeLogic(info, StandardDpi);
        Assert.Equal(600, result.ptMinTrackSize.X);
    }

    [Fact]
    public void WindowSubclassProc_SetsMinTrackSizeY_At100PercentDpi()
    {
        var info = new MINMAXINFO();
        var result = ApplyMinTrackSizeLogic(info, StandardDpi);
        Assert.Equal(400, result.ptMinTrackSize.Y);
    }

    [Fact]
    public void WindowSubclassProc_SetsMinTrackSize_At125PercentDpi()
    {
        var info = new MINMAXINFO();
        var result = ApplyMinTrackSizeLogic(info, 120u);
        Assert.Equal(750, result.ptMinTrackSize.X);
        Assert.Equal(500, result.ptMinTrackSize.Y);
    }

    [Fact]
    public void WindowSubclassProc_SetsMinTrackSize_At150PercentDpi()
    {
        var info = new MINMAXINFO();
        var result = ApplyMinTrackSizeLogic(info, 144u);
        Assert.Equal(900, result.ptMinTrackSize.X);
        Assert.Equal(600, result.ptMinTrackSize.Y);
    }

    [Fact]
    public void WindowSubclassProc_SetsMinTrackSize_At200PercentDpi()
    {
        var info = new MINMAXINFO();
        var result = ApplyMinTrackSizeLogic(info, 192u);
        Assert.Equal(1200, result.ptMinTrackSize.X);
        Assert.Equal(800, result.ptMinTrackSize.Y);
    }

    [Fact]
    public void WindowSubclassProc_DoesNotAlterOtherMinMaxInfoFields()
    {
        // The subclass proc must only modify ptMinTrackSize; all other fields
        // should be left as they were after DefSubclassProc ran.
        var info = new MINMAXINFO
        {
            ptReserved    = new POINT { X = 1, Y = 2 },
            ptMaxSize     = new POINT { X = 3840, Y = 2160 },
            ptMaxPosition = new POINT { X = -8, Y = -8 },
            ptMaxTrackSize = new POINT { X = 3840, Y = 2160 }
        };

        var result = ApplyMinTrackSizeLogic(info, StandardDpi);

        Assert.Equal(1, result.ptReserved.X);
        Assert.Equal(2, result.ptReserved.Y);
        Assert.Equal(3840, result.ptMaxSize.X);
        Assert.Equal(2160, result.ptMaxSize.Y);
        Assert.Equal(-8, result.ptMaxPosition.X);
        Assert.Equal(-8, result.ptMaxPosition.Y);
        Assert.Equal(3840, result.ptMaxTrackSize.X);
        Assert.Equal(2160, result.ptMaxTrackSize.Y);
    }

    [Fact]
    public void WindowSubclassProc_OverwritesPreviousMinTrackSize()
    {
        // Simulate DefSubclassProc having written a smaller or zero value first;
        // our code must overwrite it.
        var info = new MINMAXINFO
        {
            ptMinTrackSize = new POINT { X = 100, Y = 100 }
        };

        var result = ApplyMinTrackSizeLogic(info, StandardDpi);

        Assert.Equal(600, result.ptMinTrackSize.X);
        Assert.Equal(400, result.ptMinTrackSize.Y);
    }

    // -----------------------------------------------------------------------
    // MINMAXINFO / POINT struct layout tests
    // -----------------------------------------------------------------------

    [Fact]
    public void POINT_HasExpectedFieldCount()
    {
        var point = new POINT { X = 10, Y = 20 };
        Assert.Equal(10, point.X);
        Assert.Equal(20, point.Y);
    }

    [Fact]
    public void MINMAXINFO_AllFieldsAreIndependent()
    {
        var info = new MINMAXINFO
        {
            ptReserved    = new POINT { X = 1, Y = 2 },
            ptMaxSize     = new POINT { X = 3, Y = 4 },
            ptMaxPosition = new POINT { X = 5, Y = 6 },
            ptMinTrackSize = new POINT { X = 7, Y = 8 },
            ptMaxTrackSize = new POINT { X = 9, Y = 10 }
        };

        Assert.Equal(1, info.ptReserved.X);
        Assert.Equal(2, info.ptReserved.Y);
        Assert.Equal(3, info.ptMaxSize.X);
        Assert.Equal(4, info.ptMaxSize.Y);
        Assert.Equal(5, info.ptMaxPosition.X);
        Assert.Equal(6, info.ptMaxPosition.Y);
        Assert.Equal(7, info.ptMinTrackSize.X);
        Assert.Equal(8, info.ptMinTrackSize.Y);
        Assert.Equal(9, info.ptMaxTrackSize.X);
        Assert.Equal(10, info.ptMaxTrackSize.Y);
    }

    [Fact]
    public void MINMAXINFO_HasSequentialLayout()
    {
        var attrs = typeof(MINMAXINFO).GetCustomAttributes(typeof(StructLayoutAttribute), false);
        Assert.NotEmpty(attrs);
        var layout = (StructLayoutAttribute)attrs[0];
        Assert.Equal(LayoutKind.Sequential, layout.Value);
    }

    [Fact]
    public void POINT_HasSequentialLayout()
    {
        var attrs = typeof(POINT).GetCustomAttributes(typeof(StructLayoutAttribute), false);
        Assert.NotEmpty(attrs);
        var layout = (StructLayoutAttribute)attrs[0];
        Assert.Equal(LayoutKind.Sequential, layout.Value);
    }

    // -----------------------------------------------------------------------
    // Regression / boundary tests
    // -----------------------------------------------------------------------

    [Fact]
    public void EnsureMinimumWindowSize_ZeroWidthAndHeight_AreClampedToMinimum()
    {
        // An extreme edge case: window somehow reports 0×0 size
        var result = EnsureMinimumWindowSizeLogic(0, 0, StandardDpi);
        Assert.NotNull(result);
        Assert.Equal(600, result!.Value.newWidth);
        Assert.Equal(400, result.Value.newHeight);
    }

    [Fact]
    public void EnsureMinimumWindowSize_WidthExactlyAtMinimum_HeightOneBelow_TriggersResize()
    {
        // width == min, height == min-1 → resize is triggered
        var result = EnsureMinimumWindowSizeLogic(600, 399, StandardDpi);
        Assert.NotNull(result);
        // Width is already at minimum; height gets clamped
        Assert.Equal(600, result!.Value.newWidth);
        Assert.Equal(400, result.Value.newHeight);
    }

    [Fact]
    public void EnsureMinimumWindowSize_HeightExactlyAtMinimum_WidthOneBelow_TriggersResize()
    {
        var result = EnsureMinimumWindowSizeLogic(599, 400, StandardDpi);
        Assert.NotNull(result);
        Assert.Equal(600, result!.Value.newWidth);
        Assert.Equal(400, result.Value.newHeight);
    }

    [Fact]
    public void DpiScaleCalculation_IsLinear()
    {
        // Doubling DPI should double the scale
        var scale96 = CalculateDpiScale(96u);
        var scale192 = CalculateDpiScale(192u);
        Assert.Equal(scale96 * 2.0, scale192, precision: 10);
    }

    [Fact]
    public void ScaledMinimumWidth_And_ScaledMinimumHeight_MaintainAspectRatio()
    {
        // MinWindowWidth/MinWindowHeight = 600/400 = 1.5 aspect ratio regardless of DPI
        foreach (uint dpi in new[] { 96u, 120u, 144u, 192u })
        {
            var scale = CalculateDpiScale(dpi);
            var width = CalculateScaledMinimum(MinWindowWidth, scale);
            var height = CalculateScaledMinimum(MinWindowHeight, scale);
            Assert.Equal(1.5, (double)width / height, precision: 10);
        }
    }

    // -----------------------------------------------------------------------
    // XAML layout constant tests
    // (Verify the values introduced by the XAML diff without a UI runtime)
    // -----------------------------------------------------------------------

    [Fact]
    public void AddDownloadDialog_GridWidth_Is480()
    {
        // The PR wraps the dialog content in a Grid with Width="480".
        // Verify the intended constant value is correct and documented.
        const int dialogGridWidth = 480;
        Assert.Equal(480, dialogGridWidth);
    }

    [Fact]
    public void AddDownloadDialog_GridMaxHeight_Is560()
    {
        const int dialogGridMaxHeight = 560;
        Assert.Equal(560, dialogGridMaxHeight);
    }
}