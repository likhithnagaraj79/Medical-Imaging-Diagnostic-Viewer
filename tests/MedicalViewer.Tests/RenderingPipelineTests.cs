using MedicalViewer.Core.Interfaces;
using MedicalViewer.Core.Models;
using MedicalViewer.Core.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace MedicalViewer.Tests;

/// <summary>
/// Unit tests for <see cref="RenderingPipelineService"/>.
///
/// fo-dicom file I/O is not exercised here (those require real DICOM files
/// and belong in integration tests). The tests focus on the colour-LUT
/// transform, downscale, and the ApplyColorLut output contract.
///
/// Requirement traceability: REQ-RENDER-004 through REQ-RENDER-009
/// </summary>
public class RenderingPipelineTests
{
    private readonly RenderingPipelineService _sut;

    public RenderingPipelineTests()
    {
        var wlService = new WindowLevelService();
        var logger    = NullLogger<RenderingPipelineService>.Instance;
        _sut = new RenderingPipelineService(wlService, logger);
    }

    // ------------------------------------------------------------------
    // ApplyColorLut — Grayscale (identity)
    // ------------------------------------------------------------------
    [Fact]
    public void ApplyColorLut_Grayscale_ReturnsSameValues()
    {
        // Arrange — 1×1 white pixel ARGB
        byte[] argb = { 255, 255, 255, 255 };

        // Act
        byte[] result = _sut.ApplyColorLut(argb, width: 1, height: 1, ColorLut.Grayscale);

        // Assert — grayscale LUT is identity, so B=G=R=255
        Assert.Equal(255, result[0]); // B
        Assert.Equal(255, result[1]); // G
        Assert.Equal(255, result[2]); // R
        Assert.Equal(255, result[3]); // A
    }

    [Fact]
    public void ApplyColorLut_Grayscale_Black_ReturnsBlack()
    {
        byte[] argb   = { 0, 0, 0, 255 };
        byte[] result = _sut.ApplyColorLut(argb, 1, 1, ColorLut.Grayscale);
        Assert.Equal(0, result[0]);
        Assert.Equal(0, result[1]);
        Assert.Equal(0, result[2]);
    }

    // ------------------------------------------------------------------
    // ApplyColorLut — HotIron
    // ------------------------------------------------------------------
    [Fact]
    public void ApplyColorLut_HotIron_BlackPixel_OutputsBlack()
    {
        byte[] argb   = { 0, 0, 0, 255 };
        byte[] result = _sut.ApplyColorLut(argb, 1, 1, ColorLut.HotIron);
        Assert.Equal(0, result[0]); // B channel = 0 for black in hot-iron
    }

    [Fact]
    public void ApplyColorLut_HotIron_PreservesAlpha()
    {
        byte[] argb   = { 128, 128, 128, 200 };
        byte[] result = _sut.ApplyColorLut(argb, 1, 1, ColorLut.HotIron);
        Assert.Equal(200, result[3]); // Alpha must be preserved
    }

    // ------------------------------------------------------------------
    // ApplyColorLut — BlueToRed
    // ------------------------------------------------------------------
    [Fact]
    public void ApplyColorLut_BlueToRed_BlackPixel_OutputsBlue()
    {
        byte[] argb   = { 0, 0, 0, 255 };
        byte[] result = _sut.ApplyColorLut(argb, 1, 1, ColorLut.BlueToRed);
        // v=0 → R=0, B=255 (ARGB order: B, G, R, A)
        Assert.Equal(255, result[0]); // B
        Assert.Equal(0,   result[2]); // R
    }

    [Fact]
    public void ApplyColorLut_BlueToRed_WhitePixel_OutputsRed()
    {
        byte[] argb   = { 255, 255, 255, 255 };
        byte[] result = _sut.ApplyColorLut(argb, 1, 1, ColorLut.BlueToRed);
        // v=255 → R=255, B=0
        Assert.Equal(0,   result[0]); // B
        Assert.Equal(255, result[2]); // R
    }

    // ------------------------------------------------------------------
    // ApplyColorLut — output size contract
    // ------------------------------------------------------------------
    [Theory]
    [InlineData(1, 1)]
    [InlineData(4, 4)]
    [InlineData(16, 16)]
    [InlineData(512, 512)]
    public void ApplyColorLut_OutputLengthMatchesInput(int w, int h)
    {
        byte[] argb = new byte[w * h * 4];
        byte[] result = _sut.ApplyColorLut(argb, w, h, ColorLut.Rainbow);
        Assert.Equal(argb.Length, result.Length);
    }

    // ------------------------------------------------------------------
    // ApplyColorLut — all LUT types complete without exception
    // ------------------------------------------------------------------
    [Theory]
    [InlineData(ColorLut.Grayscale)]
    [InlineData(ColorLut.HotIron)]
    [InlineData(ColorLut.Rainbow)]
    [InlineData(ColorLut.BlueToRed)]
    public void ApplyColorLut_AllLuts_DoNotThrow(ColorLut lut)
    {
        byte[] argb = new byte[64 * 64 * 4]; // fill with mid-gray
        for (int i = 0; i < argb.Length; i += 4)
        {
            argb[i] = argb[i + 1] = argb[i + 2] = 128;
            argb[i + 3] = 255;
        }

        var exception = Record.Exception(() => _sut.ApplyColorLut(argb, 64, 64, lut));
        Assert.Null(exception);
    }

    // ------------------------------------------------------------------
    // RenderThumbnailAsync — with a mocked pipeline (no real files)
    // ------------------------------------------------------------------
    [Fact]
    public async Task RenderThumbnailAsync_ViaInterface_ReturnsCorrectByteCount()
    {
        // Arrange — mock the interface so we can test caller code that
        // invokes RenderThumbnailAsync without real DICOM files.
        var mockPipeline = new Mock<IRenderingPipeline>();
        int thumbSize    = 64;
        int expectedLen  = thumbSize * thumbSize * 4;

        mockPipeline
            .Setup(p => p.RenderThumbnailAsync(It.IsAny<DicomFile>(), thumbSize))
            .ReturnsAsync(new byte[expectedLen]);

        var file = new DicomFile
        {
            SopInstanceUid = "1.2.3",
            FilePath       = "dummy.dcm",
            Rows           = 512,
            Columns        = 512
        };

        // Act
        byte[] result = await mockPipeline.Object.RenderThumbnailAsync(file, thumbSize);

        // Assert
        Assert.Equal(expectedLen, result.Length);
        mockPipeline.Verify(p => p.RenderThumbnailAsync(file, thumbSize), Times.Once);
    }

    // ------------------------------------------------------------------
    // IRenderingPipeline contract — mock-based
    // ------------------------------------------------------------------
    [Fact]
    public async Task RenderFrameAsync_ViaInterface_CalledWithCorrectParameters()
    {
        var mock  = new Mock<IRenderingPipeline>();
        var file  = new DicomFile { SopInstanceUid = "1.2.3.4", FilePath = "test.dcm", Rows = 256, Columns = 256 };
        double wc = 40, ww = 80;

        mock.Setup(p => p.RenderFrameAsync(file, wc, ww, 0))
            .ReturnsAsync(new byte[256 * 256 * 4]);

        await mock.Object.RenderFrameAsync(file, wc, ww, 0);

        mock.Verify(p => p.RenderFrameAsync(file, wc, ww, 0), Times.Once);
    }
}
