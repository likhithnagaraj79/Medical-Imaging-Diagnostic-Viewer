using MedicalViewer.Core.Services;
using Xunit;

namespace MedicalViewer.Tests;

/// <summary>
/// Unit tests for <see cref="WindowLevelService"/>.
/// Covers the DICOM VOI LUT linear function (PS3.3 C.11.2.1.2).
///
/// Requirement traceability: REQ-RENDER-001, REQ-RENDER-002, REQ-RENDER-003
/// </summary>
public class WindowLevelServiceTests
{
    private readonly WindowLevelService _sut = new();

    // ------------------------------------------------------------------
    // ApplyWindowLevel — boundary conditions
    // ------------------------------------------------------------------
    [Fact]
    public void ApplyWindowLevel_BelowWindow_Returns0()
    {
        // Pixel value well below window lower bound → display black
        byte result = _sut.ApplyWindowLevel(-1000, windowCenter: 40, windowWidth: 80);
        Assert.Equal(0, result);
    }

    [Fact]
    public void ApplyWindowLevel_AboveWindow_Returns255()
    {
        // Pixel value well above window upper bound → display white
        byte result = _sut.ApplyWindowLevel(9999, windowCenter: 40, windowWidth: 80);
        Assert.Equal(255, result);
    }

    [Fact]
    public void ApplyWindowLevel_AtWindowCenter_ReturnsApproximatelyMidGray()
    {
        // The DICOM standard formula maps the centre to a value near 128
        byte result = _sut.ApplyWindowLevel(40, windowCenter: 40, windowWidth: 80);
        Assert.InRange(result, 120, 135);
    }

    [Theory]
    [InlineData(40,   80)]   // CT brain
    [InlineData(-500, 1500)] // CT lung
    [InlineData(400,  1800)] // CT bone
    public void ApplyWindowLevel_LowerBound_Returns0(double wc, double ww)
    {
        double lower = wc - 0.5 - (ww - 1) / 2.0;
        byte result  = _sut.ApplyWindowLevel(lower, wc, ww);
        Assert.Equal(0, result);
    }

    [Fact]
    public void ApplyWindowLevel_WindowWidthOne_DoesNotThrow()
    {
        // Minimum window width of 1 should not produce divide-by-zero
        var exception = Record.Exception(() => _sut.ApplyWindowLevel(40, 40, 1));
        Assert.Null(exception);
    }

    [Fact]
    public void ApplyWindowLevel_WindowWidthZero_ClampsToOne()
    {
        // Width < 1 must be clamped to 1 — no crash expected
        var exception = Record.Exception(() => _sut.ApplyWindowLevel(40, 40, 0));
        Assert.Null(exception);
    }

    // ------------------------------------------------------------------
    // BuildLookupTable
    // ------------------------------------------------------------------
    [Fact]
    public void BuildLookupTable_DefaultSize_Returns65536Entries()
    {
        var lut = _sut.BuildLookupTable(40, 80);
        Assert.Equal(65536, lut.Length);
    }

    [Fact]
    public void BuildLookupTable_FirstEntryAlwaysZero()
    {
        // Index 0 is always below any reasonable window
        var lut = _sut.BuildLookupTable(windowCenter: 32768, windowWidth: 100, tableSize: 65536);
        Assert.Equal(0, lut[0]);
    }

    [Fact]
    public void BuildLookupTable_LastEntryAlways255()
    {
        var lut = _sut.BuildLookupTable(windowCenter: 0, windowWidth: 100, tableSize: 65536);
        Assert.Equal(255, lut[65535]);
    }

    [Fact]
    public void BuildLookupTable_IsMonotonicallyNonDecreasing()
    {
        var lut = _sut.BuildLookupTable(32768, 4096, 65536);
        for (int i = 1; i < lut.Length; i++)
            Assert.True(lut[i] >= lut[i - 1],
                $"LUT is not monotonically non-decreasing at index {i}");
    }

    // ------------------------------------------------------------------
    // ApplyRescale (CT Hounsfield units)
    // ------------------------------------------------------------------
    [Fact]
    public void ApplyRescale_StandardCT_ConvertsToHounsfieldUnits()
    {
        // Standard CT: slope=1, intercept=-1024
        double hu = _sut.ApplyRescale(1024, slope: 1, intercept: -1024);
        Assert.Equal(0.0, hu);      // water = 0 HU
    }

    [Fact]
    public void ApplyRescale_AirValue_ReturnsNegative1000()
    {
        double hu = _sut.ApplyRescale(24, slope: 1, intercept: -1024);
        Assert.Equal(-1000.0, hu);  // air ≈ -1000 HU
    }

    [Fact]
    public void ApplyRescale_BoneValue_ReturnsPositive()
    {
        double hu = _sut.ApplyRescale(1424, slope: 1, intercept: -1024);
        Assert.Equal(400.0, hu);    // compact bone ≈ +400 HU
    }

    // ------------------------------------------------------------------
    // GetModalityPreset
    // ------------------------------------------------------------------
    [Theory]
    [InlineData("CT", "lung",    -500, 1500)]
    [InlineData("CT", "bone",    400,  1800)]
    [InlineData("CT", "brain",   40,   80)]
    [InlineData("CT", "liver",   60,   150)]
    public void GetModalityPreset_KnownCTPresets_ReturnCorrectValues(
        string modality, string description, double expectedWC, double expectedWW)
    {
        var (wc, ww) = _sut.GetModalityPreset(modality, description);
        Assert.Equal(expectedWC, wc);
        Assert.Equal(expectedWW, ww);
    }

    [Fact]
    public void GetModalityPreset_UnknownModality_ReturnsFallback()
    {
        var (wc, ww) = _sut.GetModalityPreset("XR", null);
        Assert.True(ww > 0, "Window width must be positive.");
    }

    // ------------------------------------------------------------------
    // AutoWindowLevel
    // ------------------------------------------------------------------
    [Fact]
    public void AutoWindowLevel_EmptyInput_ReturnsFallbackWithoutThrow()
    {
        var (wc, ww) = _sut.AutoWindowLevel(Array.Empty<double>());
        Assert.True(ww >= 1);
    }

    [Fact]
    public void AutoWindowLevel_UniformData_ReturnsNarrowWindow()
    {
        double[] data = Enumerable.Repeat(100.0, 1000).ToArray();
        var (wc, ww) = _sut.AutoWindowLevel(data);
        Assert.Equal(100.0, wc, precision: 5);
        Assert.Equal(1.0, ww, precision: 5);
    }

    [Fact]
    public void AutoWindowLevel_WideSpread_ReturnsBroadWindow()
    {
        double[] data = Enumerable.Range(0, 1000).Select(i => (double)i).ToArray();
        var (_, ww) = _sut.AutoWindowLevel(data);
        Assert.True(ww > 100, "Wide-spread data should produce wide window.");
    }
}
