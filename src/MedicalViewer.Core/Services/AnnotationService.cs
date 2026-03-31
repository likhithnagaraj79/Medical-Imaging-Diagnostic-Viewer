using System.Text.Json;
using MedicalViewer.Core.Interfaces;
using MedicalViewer.Core.Models;
using Microsoft.Extensions.Logging;

namespace MedicalViewer.Core.Services;

/// <summary>
/// Business logic for creating, validating, and serialising/deserialising annotations.
/// Coordinate system: image-space pixels (0,0) = top-left corner.
/// </summary>
public class AnnotationService
{
    private readonly IAnnotationRepository _repo;
    private readonly ILogger<AnnotationService> _logger;

    public AnnotationService(IAnnotationRepository repo, ILogger<AnnotationService> logger)
    {
        _repo   = repo;
        _logger = logger;
    }

    public Task<IEnumerable<Annotation>> GetAnnotationsAsync(int dicomFileId, int? frameIndex = null)
        => _repo.GetByDicomFileAsync(dicomFileId, frameIndex);

    /// <summary>Creates and persists a LINE annotation.</summary>
    public async Task<Annotation> AddLineAsync(int dicomFileId, int frameIndex,
        double x1, double y1, double x2, double y2,
        string color = "#FFFF00", string? label = null, string? createdBy = null)
    {
        var ann = BuildAnnotation(dicomFileId, frameIndex, AnnotationType.Line,
            new { x1, y1, x2, y2 }, color, label, createdBy);
        ann.Id = await _repo.CreateAsync(ann);
        return ann;
    }

    /// <summary>Creates a RULER annotation and computes the physical measurement in mm.</summary>
    public async Task<Annotation> AddRulerAsync(int dicomFileId, int frameIndex,
        double x1, double y1, double x2, double y2,
        double pixelSpacingMm,
        string color = "#00FF00", string? createdBy = null)
    {
        double dx = x2 - x1, dy = y2 - y1;
        double lengthPx = Math.Sqrt(dx * dx + dy * dy);
        double measuredMm = lengthPx * pixelSpacingMm;

        var ann = BuildAnnotation(dicomFileId, frameIndex, AnnotationType.Ruler,
            new { x1, y1, x2, y2, measuredMm = Math.Round(measuredMm, 2) },
            color, $"{measuredMm:F1} mm", createdBy);
        ann.Id = await _repo.CreateAsync(ann);
        return ann;
    }

    /// <summary>Creates an ELLIPSE annotation.</summary>
    public async Task<Annotation> AddEllipseAsync(int dicomFileId, int frameIndex,
        double x, double y, double width, double height,
        string color = "#FF8C00", string? label = null, string? createdBy = null)
    {
        var ann = BuildAnnotation(dicomFileId, frameIndex, AnnotationType.Ellipse,
            new { x, y, width, height }, color, label, createdBy);
        ann.Id = await _repo.CreateAsync(ann);
        return ann;
    }

    /// <summary>Creates a RECTANGLE annotation.</summary>
    public async Task<Annotation> AddRectangleAsync(int dicomFileId, int frameIndex,
        double x, double y, double width, double height,
        string color = "#1E90FF", string? label = null, string? createdBy = null)
    {
        var ann = BuildAnnotation(dicomFileId, frameIndex, AnnotationType.Rectangle,
            new { x, y, width, height }, color, label, createdBy);
        ann.Id = await _repo.CreateAsync(ann);
        return ann;
    }

    /// <summary>Creates a TEXT annotation at the given image-space coordinate.</summary>
    public async Task<Annotation> AddTextAsync(int dicomFileId, int frameIndex,
        double x, double y, string text,
        string color = "#FFFFFF", string? createdBy = null)
    {
        if (string.IsNullOrWhiteSpace(text)) throw new ArgumentException("Text cannot be empty.");

        var ann = BuildAnnotation(dicomFileId, frameIndex, AnnotationType.Text,
            new { x, y, text }, color, text, createdBy);
        ann.Id = await _repo.CreateAsync(ann);
        return ann;
    }

    /// <summary>Creates a FREEHAND polygon annotation.</summary>
    public async Task<Annotation> AddFreehandAsync(int dicomFileId, int frameIndex,
        IEnumerable<(double x, double y)> points,
        string color = "#FF00FF", string? label = null, string? createdBy = null)
    {
        var pts = points.Select(p => new { p.x, p.y }).ToArray();
        if (pts.Length < 2) throw new ArgumentException("Freehand requires at least 2 points.");

        var ann = BuildAnnotation(dicomFileId, frameIndex, AnnotationType.Freehand,
            new { points = pts }, color, label, createdBy);
        ann.Id = await _repo.CreateAsync(ann);
        return ann;
    }

    public async Task UpdateLabelAsync(int annotationId, string label)
    {
        var ann = await _repo.GetByIdAsync(annotationId)
            ?? throw new KeyNotFoundException($"Annotation {annotationId} not found.");
        ann.Label     = label;
        ann.UpdatedAt = DateTime.UtcNow;
        await _repo.UpdateAsync(ann);
    }

    public Task DeleteAnnotationAsync(int annotationId) => _repo.DeleteAsync(annotationId);

    public Task ClearAllAnnotationsAsync(int dicomFileId) => _repo.DeleteAllForFileAsync(dicomFileId);

    // ------------------------------------------------------------------
    // Geometry helpers (used by UI hit-testing)
    // ------------------------------------------------------------------

    /// <summary>Returns true if point (px,py) is within the bounding region of an annotation.</summary>
    public bool HitTest(Annotation ann, double px, double py, double tolerance = 5.0)
    {
        var d = ann.GetDataDictionary();
        return ann.AnnotationType switch
        {
            AnnotationType.Line  or
            AnnotationType.Ruler or
            AnnotationType.Arrow => HitTestLine(d, px, py, tolerance),

            AnnotationType.Ellipse     => HitTestEllipse(d, px, py, tolerance),
            AnnotationType.Rectangle   => HitTestRect(d, px, py, tolerance),
            AnnotationType.Text        => HitTestPoint(d, px, py, tolerance * 4),
            AnnotationType.Freehand    => HitTestFreehand(d, px, py, tolerance),
            _                          => false
        };
    }

    // ------------------------------------------------------------------
    // Private helpers
    // ------------------------------------------------------------------
    private static Annotation BuildAnnotation(int dicomFileId, int frameIndex,
        AnnotationType type, object data, string color, string? label, string? createdBy)
    {
        return new Annotation
        {
            DicomFileId    = dicomFileId,
            FrameIndex     = frameIndex,
            AnnotationType = type,
            Data           = JsonSerializer.Serialize(data),
            Color          = color,
            Label          = label,
            CreatedBy      = createdBy,
            CreatedAt      = DateTime.UtcNow,
            UpdatedAt      = DateTime.UtcNow
        };
    }

    private static bool HitTestLine(Dictionary<string, System.Text.Json.JsonElement> d,
        double px, double py, double tol)
    {
        double x1 = d["x1"].GetDouble(), y1 = d["y1"].GetDouble();
        double x2 = d["x2"].GetDouble(), y2 = d["y2"].GetDouble();
        return DistPointToSegment(px, py, x1, y1, x2, y2) <= tol;
    }

    private static bool HitTestEllipse(Dictionary<string, System.Text.Json.JsonElement> d,
        double px, double py, double tol)
    {
        double cx = d["x"].GetDouble() + d["width"].GetDouble()  / 2;
        double cy = d["y"].GetDouble() + d["height"].GetDouble() / 2;
        double rx = d["width"].GetDouble()  / 2 + tol;
        double ry = d["height"].GetDouble() / 2 + tol;
        double dx = px - cx, dy = py - cy;
        return (dx * dx) / (rx * rx) + (dy * dy) / (ry * ry) <= 1;
    }

    private static bool HitTestRect(Dictionary<string, System.Text.Json.JsonElement> d,
        double px, double py, double tol)
    {
        double x = d["x"].GetDouble(), y = d["y"].GetDouble();
        double w = d["width"].GetDouble(), h = d["height"].GetDouble();
        return px >= x - tol && px <= x + w + tol &&
               py >= y - tol && py <= y + h + tol;
    }

    private static bool HitTestPoint(Dictionary<string, System.Text.Json.JsonElement> d,
        double px, double py, double tol)
    {
        double x = d["x"].GetDouble(), y = d["y"].GetDouble();
        double dx = px - x, dy = py - y;
        return Math.Sqrt(dx * dx + dy * dy) <= tol;
    }

    private static bool HitTestFreehand(Dictionary<string, System.Text.Json.JsonElement> d,
        double px, double py, double tol)
    {
        var pts = d["points"].EnumerateArray().ToArray();
        for (int i = 0; i < pts.Length - 1; i++)
        {
            double x1 = pts[i].GetProperty("x").GetDouble();
            double y1 = pts[i].GetProperty("y").GetDouble();
            double x2 = pts[i + 1].GetProperty("x").GetDouble();
            double y2 = pts[i + 1].GetProperty("y").GetDouble();
            if (DistPointToSegment(px, py, x1, y1, x2, y2) <= tol) return true;
        }
        return false;
    }

    private static double DistPointToSegment(double px, double py,
        double x1, double y1, double x2, double y2)
    {
        double dx = x2 - x1, dy = y2 - y1;
        double lenSq = dx * dx + dy * dy;
        if (lenSq < 1e-10) return Math.Sqrt((px - x1) * (px - x1) + (py - y1) * (py - y1));
        double t = Math.Clamp(((px - x1) * dx + (py - y1) * dy) / lenSq, 0, 1);
        double nearX = x1 + t * dx, nearY = y1 + t * dy;
        return Math.Sqrt((px - nearX) * (px - nearX) + (py - nearY) * (py - nearY));
    }
}
