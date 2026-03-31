namespace MedicalViewer.Core.Services;

/// <summary>
/// Implements VOI (Value of Interest) LUT transformation per DICOM PS3.3 C.11.2.
/// Converts raw stored pixel values to 8-bit display values based on window center/width.
/// </summary>
public class WindowLevelService
{
    /// <summary>
    /// Computes an 8-bit lookup table (256 entries → but indexed up to maxPixelValue)
    /// mapping each stored pixel intensity to a display byte [0..255].
    /// </summary>
    /// <param name="windowCenter">VOI window center.</param>
    /// <param name="windowWidth">VOI window width (must be ≥ 1).</param>
    /// <param name="tableSize">Number of entries in the LUT (defaults to 65536 for 16-bit images).</param>
    public byte[] BuildLookupTable(double windowCenter, double windowWidth, int tableSize = 65536)
    {
        if (windowWidth < 1) windowWidth = 1;

        var lut = new byte[tableSize];
        double lower = windowCenter - 0.5 - (windowWidth - 1) / 2.0;
        double upper = windowCenter - 0.5 + (windowWidth - 1) / 2.0;

        for (int i = 0; i < tableSize; i++)
        {
            lut[i] = ComputeOutputValue(i, lower, upper);
        }

        return lut;
    }

    /// <summary>
    /// Applies the linear VOI function to a single pixel value.
    /// Follows the DICOM standard formula exactly.
    /// </summary>
    public byte ApplyWindowLevel(double pixelValue, double windowCenter, double windowWidth)
    {
        if (windowWidth < 1) windowWidth = 1;
        double lower = windowCenter - 0.5 - (windowWidth - 1) / 2.0;
        double upper = windowCenter - 0.5 + (windowWidth - 1) / 2.0;
        return ComputeOutputValue(pixelValue, lower, upper);
    }

    /// <summary>
    /// Applies the rescale transformation (Hounsfield Unit conversion for CT):
    ///   HU = pixel × slope + intercept
    /// </summary>
    public double ApplyRescale(int storedPixel, double slope, double intercept)
        => storedPixel * slope + intercept;

    /// <summary>
    /// Computes default window center and width for a full 12-bit CT range
    /// or provides modality-specific presets.
    /// </summary>
    public (double center, double width) GetModalityPreset(string modality, string? description = null)
    {
        string key = $"{modality?.ToUpper()}:{description?.ToLower()}";

        return key switch
        {
            // CT presets
            var s when s.StartsWith("CT:") && (s.Contains("lung") || s.Contains("chest")) => (-500, 1500),
            var s when s.StartsWith("CT:") && s.Contains("bone")  => (400,  1800),
            var s when s.StartsWith("CT:") && s.Contains("brain") => (40,   80),
            var s when s.StartsWith("CT:") && s.Contains("liver") => (60,   150),
            var s when s.StartsWith("CT:") && s.Contains("abdom") => (50,   350),
            var s when s.StartsWith("CT:")                         => (40,   400),
            // MR — wide default
            var s when s.StartsWith("MR:")                         => (500,  1000),
            // CR / DX
            var s when s.StartsWith("CR:") || s.StartsWith("DX:")  => (2048, 4096),
            // Ultrasound
            var s when s.StartsWith("US:")                         => (128,  256),
            // Generic fallback
            _ => (128, 256)
        };
    }

    /// <summary>
    /// Automatically estimates optimal window/level by computing the mean and
    /// standard deviation of an 8-bit histogram over the image pixel data.
    /// </summary>
    /// <param name="pixelValues">Array of raw (rescaled) pixel values.</param>
    public (double center, double width) AutoWindowLevel(IReadOnlyList<double> pixelValues)
    {
        if (pixelValues.Count == 0) return (128, 256);

        double sum = 0;
        foreach (var v in pixelValues) sum += v;
        double mean = sum / pixelValues.Count;

        double varSum = 0;
        foreach (var v in pixelValues) varSum += (v - mean) * (v - mean);
        double stdDev = Math.Sqrt(varSum / pixelValues.Count);

        double width  = stdDev * 4;
        if (width < 1) width = 1;

        return (mean, width);
    }

    // ------------------------------------------------------------------
    // Private helpers
    // ------------------------------------------------------------------
    private static byte ComputeOutputValue(double pixelValue, double lower, double upper)
    {
        if (pixelValue <= lower) return 0;
        if (pixelValue >  upper) return 255;

        double range = upper - lower;
        if (range < 1e-10) return pixelValue <= lower ? (byte)0 : (byte)255;

        return (byte)(((pixelValue - lower) / range) * 255.0 + 0.5);
    }
}
