using System.Text.Json;

namespace MedicalViewer.Core.Models;

public enum AnnotationType
{
    Line,
    Ruler,          // Line with measurement label in mm
    Ellipse,
    Rectangle,
    Freehand,
    Text,
    Arrow
}

/// <summary>
/// Represents a user-drawn annotation overlay on a specific DICOM frame.
/// Coordinates are stored in image-space pixels (not screen pixels).
/// </summary>
public class Annotation
{
    public int Id { get; set; }

    public int DicomFileId { get; set; }

    /// <summary>0-based frame index for multi-frame DICOM objects.</summary>
    public int FrameIndex { get; set; } = 0;

    public AnnotationType AnnotationType { get; set; }

    /// <summary>
    /// JSON payload — structure depends on AnnotationType:
    ///   Line/Arrow: { x1, y1, x2, y2 }
    ///   Ellipse/Rectangle: { x, y, width, height }
    ///   Ruler: { x1, y1, x2, y2, measuredMm }
    ///   Freehand: { points: [{x,y},...] }
    ///   Text: { x, y, text }
    /// </summary>
    public string Data { get; set; } = "{}";

    /// <summary>CSS-style hex color, e.g. "#FFFF00".</summary>
    public string Color { get; set; } = "#FFFF00";

    public string? Label { get; set; }

    public string? CreatedBy { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    // Navigation
    public DicomFile? DicomFile { get; set; }

    /// <summary>Deserialises the JSON payload into a dictionary for rendering.</summary>
    public Dictionary<string, JsonElement> GetDataDictionary()
    {
        return JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(Data)
               ?? new Dictionary<string, JsonElement>();
    }
}
