namespace MedicalViewer.Core.Models;

/// <summary>
/// Represents a DICOM Study — a collection of series acquired during one imaging session.
/// </summary>
public class Study
{
    public int Id { get; set; }

    /// <summary>DICOM tag (0020,000D).</summary>
    public string StudyInstanceUid { get; set; } = string.Empty;

    public int PatientId { get; set; }

    /// <summary>DICOM tag (0008,0020).</summary>
    public DateOnly? StudyDate { get; set; }

    /// <summary>DICOM tag (0008,0030).</summary>
    public TimeOnly? StudyTime { get; set; }

    /// <summary>DICOM tag (0008,1030).</summary>
    public string? StudyDescription { get; set; }

    /// <summary>DICOM tag (0008,0050).</summary>
    public string? AccessionNumber { get; set; }

    /// <summary>DICOM tag (0008,0090).</summary>
    public string? ReferringPhysician { get; set; }

    /// <summary>DICOM tag (0008,0080).</summary>
    public string? InstitutionName { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    // Navigation
    public Patient? Patient { get; set; }
    public List<Series> SeriesList { get; set; } = new();

    public string DisplayDate => StudyDate?.ToString("MMM dd, yyyy") ?? "Unknown Date";

    public string Summary =>
        $"{StudyDescription ?? "Study"} — {DisplayDate} | {SeriesList.Count} series";
}
