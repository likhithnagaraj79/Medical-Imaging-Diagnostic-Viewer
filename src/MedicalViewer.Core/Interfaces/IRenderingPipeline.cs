using MedicalViewer.Core.Models;

namespace MedicalViewer.Core.Interfaces;

/// <summary>
/// Abstraction over the image rendering pipeline — separates rendering logic
/// from UI code and enables unit testing without a display context.
/// </summary>
public interface IRenderingPipeline
{
    /// <summary>
    /// Loads raw pixel data from a DICOM file and converts it to a displayable bitmap
    /// after applying the specified window/level transformation.
    /// </summary>
    /// <param name="dicomFile">Metadata record for the instance to render.</param>
    /// <param name="windowCenter">Brightness midpoint in Hounsfield Units (or stored pixel values).</param>
    /// <param name="windowWidth">Contrast range in Hounsfield Units (or stored pixel values).</param>
    /// <param name="frameIndex">0-based frame index for multi-frame objects.</param>
    /// <returns>32-bit ARGB pixel data (width × height × 4 bytes).</returns>
    Task<byte[]> RenderFrameAsync(DicomFile dicomFile, double windowCenter, double windowWidth, int frameIndex = 0);

    /// <summary>Generates a down-scaled thumbnail for the series browser panel.</summary>
    Task<byte[]> RenderThumbnailAsync(DicomFile dicomFile, int thumbnailSize = 128);

    /// <summary>Applies pseudo-colour LUT to a rendered ARGB frame.</summary>
    byte[] ApplyColorLut(byte[] argbData, int width, int height, ColorLut lut);
}

public enum ColorLut
{
    Grayscale,
    HotIron,
    Rainbow,
    BlueToRed
}
