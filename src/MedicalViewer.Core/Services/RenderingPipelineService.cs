using FellowOakDicom;
using FellowOakDicom.Imaging;
using FellowOakDicom.Imaging.Codec;
using Microsoft.Extensions.Logging;
using MedicalViewer.Core.Interfaces;
using MedicalViewer.Core.Models;
using MedicalViewer.Core.Services;

namespace MedicalViewer.Core.Services;

/// <summary>
/// Core rendering pipeline: DICOM → raw pixels → window/level LUT → 32-bit ARGB byte array.
///
/// Pipeline stages:
///   1. Load pixel data via fo-dicom (handles all transfer syntaxes including JPEG2000, RLE)
///   2. Apply rescale (slope + intercept) to get Hounsfield / physical values
///   3. Apply VOI LUT (window center / width) to produce 8-bit output values
///   4. Map to 32-bit ARGB (R=G=B for greyscale; or apply colour LUT)
/// </summary>
public class RenderingPipelineService : IRenderingPipeline
{
    private readonly WindowLevelService _wlService;
    private readonly ILogger<RenderingPipelineService> _logger;

    public RenderingPipelineService(
        WindowLevelService wlService,
        ILogger<RenderingPipelineService> logger)
    {
        _wlService = wlService;
        _logger    = logger;
    }

    /// <inheritdoc/>
    public async Task<byte[]> RenderFrameAsync(
        DicomFile dicomFile,
        double windowCenter,
        double windowWidth,
        int frameIndex = 0)
    {
        ArgumentNullException.ThrowIfNull(dicomFile);

        _logger.LogDebug("Rendering frame {Frame} of {Path} WC={WC} WW={WW}",
            frameIndex, dicomFile.FilePath, windowCenter, windowWidth);

        var foFile  = await FellowOakDicom.DicomFile.OpenAsync(dicomFile.FilePath);
        var dataset = foFile.Dataset;

        // Ensure transfer syntax is decoded
        if (dataset.InternalTransferSyntax.IsEncapsulated)
            dataset = dataset.Clone(DicomTransferSyntax.ExplicitVRLittleEndian);

        int rows    = dataset.GetSingleValue<int>(DicomTag.Rows);
        int columns = dataset.GetSingleValue<int>(DicomTag.Columns);
        int bitsAlloc = dataset.GetSingleValueOrDefault<int>(DicomTag.BitsAllocated, 16);

        // Extract raw pixel data for the requested frame
        var pixelData = DicomPixelData.Create(dataset);
        var frameData = pixelData.GetFrame(frameIndex);
        byte[] rawBytes = frameData.Data;

        double slope     = dicomFile.RescaleSlope;
        double intercept = dicomFile.RescaleIntercept;

        // Build VOI LUT
        int tableSize = bitsAlloc <= 8 ? 256 : 65536;
        var lut = _wlService.BuildLookupTable(windowCenter, windowWidth, tableSize);

        // Convert raw bytes → ARGB
        int pixelCount = rows * columns;
        byte[] argb = new byte[pixelCount * 4];

        if (bitsAlloc <= 8)
        {
            for (int i = 0; i < pixelCount; i++)
            {
                double hu  = _wlService.ApplyRescale(rawBytes[i], slope, intercept);
                int    idx = Math.Clamp((int)hu, 0, 255);
                byte   v   = lut[idx];
                int    off = i * 4;
                argb[off]     = v; // B
                argb[off + 1] = v; // G
                argb[off + 2] = v; // R
                argb[off + 3] = 255; // A
            }
        }
        else
        {
            // 16-bit little-endian
            for (int i = 0; i < pixelCount; i++)
            {
                short stored  = BitConverter.ToInt16(rawBytes, i * 2);
                double hu     = _wlService.ApplyRescale(stored, slope, intercept);
                int    idx    = Math.Clamp((int)(hu + 32768), 0, tableSize - 1);
                byte   v      = lut[idx];
                int    off    = i * 4;
                argb[off]     = v;
                argb[off + 1] = v;
                argb[off + 2] = v;
                argb[off + 3] = 255;
            }
        }

        return argb;
    }

    /// <inheritdoc/>
    public async Task<byte[]> RenderThumbnailAsync(DicomFile dicomFile, int thumbnailSize = 128)
    {
        var (wc, ww) = dicomFile.WindowCenter.HasValue && dicomFile.WindowWidth.HasValue
            ? (dicomFile.WindowCenter.Value, dicomFile.WindowWidth.Value)
            : _wlService.GetModalityPreset(dicomFile.Series?.Modality ?? "CT");

        var fullArgb = await RenderFrameAsync(dicomFile, wc, ww, 0);

        int rows    = dicomFile.Rows    ?? 512;
        int columns = dicomFile.Columns ?? 512;

        return DownscaleArgb(fullArgb, columns, rows, thumbnailSize, thumbnailSize);
    }

    /// <inheritdoc/>
    public byte[] ApplyColorLut(byte[] argbData, int width, int height, ColorLut lut)
    {
        byte[] output = new byte[argbData.Length];

        for (int i = 0; i < width * height; i++)
        {
            int   off = i * 4;
            byte  v   = argbData[off]; // grayscale value (R=G=B assumed)
            var (r, g, b) = MapLut(v, lut);
            output[off]     = b;
            output[off + 1] = g;
            output[off + 2] = r;
            output[off + 3] = argbData[off + 3];
        }

        return output;
    }

    // ------------------------------------------------------------------
    // Private helpers
    // ------------------------------------------------------------------

    /// <summary>Nearest-neighbour downscale of a 32-bit ARGB buffer.</summary>
    private static byte[] DownscaleArgb(byte[] src, int srcW, int srcH, int dstW, int dstH)
    {
        byte[] dst = new byte[dstW * dstH * 4];
        double xRatio = (double)srcW / dstW;
        double yRatio = (double)srcH / dstH;

        for (int y = 0; y < dstH; y++)
        {
            int srcY = (int)(y * yRatio);
            for (int x = 0; x < dstW; x++)
            {
                int srcX   = (int)(x * xRatio);
                int srcOff = (srcY * srcW + srcX) * 4;
                int dstOff = (y    * dstW + x)    * 4;

                if (srcOff + 3 < src.Length)
                {
                    dst[dstOff]     = src[srcOff];
                    dst[dstOff + 1] = src[srcOff + 1];
                    dst[dstOff + 2] = src[srcOff + 2];
                    dst[dstOff + 3] = src[srcOff + 3];
                }
            }
        }

        return dst;
    }

    private static (byte r, byte g, byte b) MapLut(byte v, ColorLut lut)
    {
        double t = v / 255.0;
        return lut switch
        {
            ColorLut.HotIron => (
                (byte)(Math.Min(255, t * 3.0 * 255)),
                (byte)(Math.Max(0, Math.Min(255, (t * 3.0 - 1) * 255))),
                (byte)(Math.Max(0, Math.Min(255, (t * 3.0 - 2) * 255)))),

            ColorLut.Rainbow => RainbowLut(t),

            ColorLut.BlueToRed => (
                (byte)(t * 255),
                0,
                (byte)((1 - t) * 255)),

            _ => (v, v, v) // Grayscale
        };
    }

    private static (byte r, byte g, byte b) RainbowLut(double t)
    {
        // HSV hue sweep 240° → 0° (blue → red)
        double hue = (1.0 - t) * 240.0;
        double s   = 1.0, vv = 1.0;
        double c   = vv * s;
        double x   = c * (1 - Math.Abs(hue / 60.0 % 2.0 - 1));
        double m   = vv - c;
        double r1, g1, b1;
        int h6 = (int)(hue / 60.0);
        (r1, g1, b1) = h6 switch
        {
            0 => (c, x, 0d),
            1 => (x, c, 0d),
            2 => (0d, c, x),
            3 => (0d, x, c),
            4 => (x, 0d, c),
            _ => (c, 0d, x)
        };
        return ((byte)((r1 + m) * 255), (byte)((g1 + m) * 255), (byte)((b1 + m) * 255));
    }
}
