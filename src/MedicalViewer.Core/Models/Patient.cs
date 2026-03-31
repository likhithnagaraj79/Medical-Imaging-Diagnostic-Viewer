namespace MedicalViewer.Core.Models;

/// <summary>
/// Represents patient demographic data, mapped from DICOM Patient module tags.
/// </summary>
public class Patient
{
    public int Id { get; set; }

    /// <summary>DICOM tag (0010,0020) — Patient ID issued by the healthcare provider.</summary>
    public string PatientId { get; set; } = string.Empty;

    /// <summary>
    /// DICOM tag (0010,0010) — Patient name in DICOM PN format: Family^Given^Middle^Prefix^Suffix.
    /// Use <see cref="DisplayName"/> for a formatted version.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>DICOM tag (0010,0030) — Patient date of birth.</summary>
    public DateOnly? DateOfBirth { get; set; }

    /// <summary>DICOM tag (0010,0040) — 'M', 'F', 'O', or 'U'.</summary>
    public char? Gender { get; set; }

    /// <summary>DICOM tag (0010,0021) — Issuer of Patient ID.</summary>
    public string? IssuerOfPatientId { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    // Navigation
    public List<Study> Studies { get; set; } = new();

    /// <summary>Converts DICOM PN (Family^Given) to a readable "Given Family" format.</summary>
    public string DisplayName
    {
        get
        {
            var parts = Name.Split('^');
            return parts.Length >= 2
                ? $"{parts[1].Trim()} {parts[0].Trim()}".Trim()
                : Name.Trim();
        }
    }

    public string AgeString
    {
        get
        {
            if (DateOfBirth is null) return "Unknown";
            var today = DateOnly.FromDateTime(DateTime.Today);
            int years = today.Year - DateOfBirth.Value.Year;
            if (today < DateOfBirth.Value.AddYears(years)) years--;
            return $"{years}Y";
        }
    }
}
