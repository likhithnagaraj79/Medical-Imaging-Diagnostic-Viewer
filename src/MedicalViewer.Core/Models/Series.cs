namespace MedicalViewer.Core.Models;

/// <summary>
/// Represents a DICOM Series — a set of images of the same modality and acquisition parameters.
/// </summary>
public class Series
{
    public int Id { get; set; }

    /// <summary>DICOM tag (0020,000E).</summary>
    public string SeriesInstanceUid { get; set; } = string.Empty;

    public int StudyId { get; set; }

    /// <summary>DICOM tag (0020,0011).</summary>
    public int? SeriesNumber { get; set; }

    /// <summary>DICOM tag (0008,103E).</summary>
    public string? SeriesDescription { get; set; }

    /// <summary>DICOM tag (0008,0060) — e.g. CT, MR, CR, DX, US, NM.</summary>
    public string? Modality { get; set; }

    /// <summary>DICOM tag (0018,0015).</summary>
    public string? BodyPartExamined { get; set; }

    public int ImageCount { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    // Navigation
    public Study? Study { get; set; }
    public List<DicomFile> DicomFiles { get; set; } = new();

    public string DisplayLabel =>
        $"Series {SeriesNumber ?? 0}: {SeriesDescription ?? Modality ?? "Unknown"} ({ImageCount} img)";
}
