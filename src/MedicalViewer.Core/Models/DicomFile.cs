namespace MedicalViewer.Core.Models;

/// <summary>
/// Represents a single DICOM SOP Instance (one image file / one frame reference).
/// </summary>
public class DicomFile
{
    public int Id { get; set; }

    /// <summary>DICOM tag (0008,0018) — globally unique instance identifier.</summary>
    public string SopInstanceUid { get; set; } = string.Empty;

    /// <summary>DICOM tag (0008,0016) — storage class, e.g. CT Image Storage.</summary>
    public string? SopClassUid { get; set; }

    public int SeriesId { get; set; }

    /// <summary>Absolute path on the local file system.</summary>
    public string FilePath { get; set; } = string.Empty;

    /// <summary>DICOM tag (0020,0013) — 1-based instance number within the series.</summary>
    public int? InstanceNumber { get; set; }

    /// <summary>DICOM tag (0028,0010).</summary>
    public int? Rows { get; set; }

    /// <summary>DICOM tag (0028,0011).</summary>
    public int? Columns { get; set; }

    /// <summary>DICOM tag (0028,0100).</summary>
    public short? BitsAllocated { get; set; }

    /// <summary>DICOM tag (0028,0101).</summary>
    public short? BitsStored { get; set; }

    /// <summary>DICOM tag (0028,0030) — physical distance in mm between pixel centers (row direction).</summary>
    public double? PixelSpacingRow { get; set; }

    /// <summary>DICOM tag (0028,0030) — physical distance in mm between pixel centers (column direction).</summary>
    public double? PixelSpacingCol { get; set; }

    /// <summary>DICOM tag (0020,1041) — distance from reference plane in mm.</summary>
    public double? SliceLocation { get; set; }

    /// <summary>DICOM tag (0028,1050) — default display window center.</summary>
    public double? WindowCenter { get; set; }

    /// <summary>DICOM tag (0028,1051) — default display window width.</summary>
    public double? WindowWidth { get; set; }

    /// <summary>DICOM tag (0028,1052) — pixel value rescaling intercept (Hounsfield for CT).</summary>
    public double RescaleIntercept { get; set; } = 0;

    /// <summary>DICOM tag (0028,1053) — pixel value rescaling slope.</summary>
    public double RescaleSlope { get; set; } = 1;

    /// <summary>DICOM tag (0028,0004) — e.g. MONOCHROME1, MONOCHROME2, RGB.</summary>
    public string? PhotometricInterpretation { get; set; }

    public DateTime CreatedAt { get; set; }

    // Navigation
    public Series? Series { get; set; }
    public List<Annotation> Annotations { get; set; } = new();
}
