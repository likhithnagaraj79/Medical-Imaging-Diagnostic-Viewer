using MedicalViewer.Core.Interfaces;
using MedicalViewer.Core.Models;
using MedicalViewer.Core.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using System.Text.Json;
using Xunit;

namespace MedicalViewer.Tests;

/// <summary>
/// Unit tests for <see cref="AnnotationService"/>.
/// The repository is mocked so no database is required.
///
/// Requirement traceability: REQ-ANNOT-001 through REQ-ANNOT-010
/// </summary>
public class AnnotationServiceTests
{
    private readonly Mock<IAnnotationRepository> _repoMock;
    private readonly AnnotationService           _sut;

    public AnnotationServiceTests()
    {
        _repoMock = new Mock<IAnnotationRepository>();
        _sut      = new AnnotationService(_repoMock.Object, NullLogger<AnnotationService>.Instance);
    }

    // ------------------------------------------------------------------
    // AddLineAsync
    // ------------------------------------------------------------------
    [Fact]
    public async Task AddLineAsync_CallsRepository_AndReturnsAnnotationWithId()
    {
        _repoMock.Setup(r => r.CreateAsync(It.IsAny<Annotation>())).ReturnsAsync(42);

        var ann = await _sut.AddLineAsync(dicomFileId: 1, frameIndex: 0,
            x1: 10, y1: 20, x2: 200, y2: 150);

        Assert.Equal(42, ann.Id);
        Assert.Equal(AnnotationType.Line, ann.AnnotationType);
        _repoMock.Verify(r => r.CreateAsync(It.IsAny<Annotation>()), Times.Once);
    }

    [Fact]
    public async Task AddLineAsync_DataContainsCoordinates()
    {
        _repoMock.Setup(r => r.CreateAsync(It.IsAny<Annotation>())).ReturnsAsync(1);

        var ann = await _sut.AddLineAsync(1, 0, x1: 5, y1: 10, x2: 50, y2: 100);

        var d = ann.GetDataDictionary();
        Assert.Equal(5.0,   d["x1"].GetDouble());
        Assert.Equal(10.0,  d["y1"].GetDouble());
        Assert.Equal(50.0,  d["x2"].GetDouble());
        Assert.Equal(100.0, d["y2"].GetDouble());
    }

    // ------------------------------------------------------------------
    // AddRulerAsync — measurement calculation
    // ------------------------------------------------------------------
    [Fact]
    public async Task AddRulerAsync_HorizontalLine_MeasurementMatchesPx_Times_Spacing()
    {
        _repoMock.Setup(r => r.CreateAsync(It.IsAny<Annotation>())).ReturnsAsync(1);

        // 100px at 0.5mm/px → 50mm
        var ann = await _sut.AddRulerAsync(1, 0,
            x1: 0, y1: 0, x2: 100, y2: 0,
            pixelSpacingMm: 0.5);

        var d = ann.GetDataDictionary();
        Assert.Equal(50.0, d["measuredMm"].GetDouble(), precision: 1);
    }

    [Fact]
    public async Task AddRulerAsync_DiagonalLine_CalculatesPythagorean()
    {
        _repoMock.Setup(r => r.CreateAsync(It.IsAny<Annotation>())).ReturnsAsync(1);

        // 3-4-5 triangle at 1mm/px → 5mm
        var ann = await _sut.AddRulerAsync(1, 0,
            x1: 0, y1: 0, x2: 3, y2: 4,
            pixelSpacingMm: 1.0);

        var d = ann.GetDataDictionary();
        Assert.Equal(5.0, d["measuredMm"].GetDouble(), precision: 1);
    }

    [Fact]
    public async Task AddRulerAsync_LabelContainsMmUnit()
    {
        _repoMock.Setup(r => r.CreateAsync(It.IsAny<Annotation>())).ReturnsAsync(1);

        var ann = await _sut.AddRulerAsync(1, 0, 0, 0, 100, 0, 0.5);

        Assert.Contains("mm", ann.Label);
    }

    // ------------------------------------------------------------------
    // AddEllipseAsync
    // ------------------------------------------------------------------
    [Fact]
    public async Task AddEllipseAsync_StoresCorrectBoundingBox()
    {
        _repoMock.Setup(r => r.CreateAsync(It.IsAny<Annotation>())).ReturnsAsync(1);

        var ann = await _sut.AddEllipseAsync(1, 0, x: 20, y: 30, width: 80, height: 40);

        var d = ann.GetDataDictionary();
        Assert.Equal(20.0, d["x"].GetDouble());
        Assert.Equal(30.0, d["y"].GetDouble());
        Assert.Equal(80.0, d["width"].GetDouble());
        Assert.Equal(40.0, d["height"].GetDouble());
        Assert.Equal(AnnotationType.Ellipse, ann.AnnotationType);
    }

    // ------------------------------------------------------------------
    // AddTextAsync — validation
    // ------------------------------------------------------------------
    [Fact]
    public async Task AddTextAsync_EmptyText_ThrowsArgumentException()
    {
        await Assert.ThrowsAsync<ArgumentException>(
            () => _sut.AddTextAsync(1, 0, 0, 0, ""));
    }

    [Fact]
    public async Task AddTextAsync_WhitespaceText_ThrowsArgumentException()
    {
        await Assert.ThrowsAsync<ArgumentException>(
            () => _sut.AddTextAsync(1, 0, 0, 0, "   "));
    }

    [Fact]
    public async Task AddTextAsync_ValidText_StoresText()
    {
        _repoMock.Setup(r => r.CreateAsync(It.IsAny<Annotation>())).ReturnsAsync(1);

        var ann = await _sut.AddTextAsync(1, 0, 100, 200, "Tumour margin");

        var d = ann.GetDataDictionary();
        Assert.Equal("Tumour margin", d["text"].GetString());
    }

    // ------------------------------------------------------------------
    // AddFreehandAsync — minimum points validation
    // ------------------------------------------------------------------
    [Fact]
    public async Task AddFreehandAsync_SinglePoint_ThrowsArgumentException()
    {
        await Assert.ThrowsAsync<ArgumentException>(
            () => _sut.AddFreehandAsync(1, 0, new[] { (0.0, 0.0) }));
    }

    [Fact]
    public async Task AddFreehandAsync_TwoPoints_Succeeds()
    {
        _repoMock.Setup(r => r.CreateAsync(It.IsAny<Annotation>())).ReturnsAsync(1);

        var ann = await _sut.AddFreehandAsync(1, 0,
            new[] { (0.0, 0.0), (10.0, 10.0) });

        Assert.Equal(AnnotationType.Freehand, ann.AnnotationType);
    }

    // ------------------------------------------------------------------
    // HitTest — Line
    // ------------------------------------------------------------------
    [Fact]
    public void HitTest_Line_PointOnSegment_ReturnsTrue()
    {
        var ann = BuildAnnotation(AnnotationType.Line,
            new { x1 = 0.0, y1 = 0.0, x2 = 100.0, y2 = 0.0 });

        Assert.True(_sut.HitTest(ann, px: 50, py: 0, tolerance: 5));
    }

    [Fact]
    public void HitTest_Line_PointFarAway_ReturnsFalse()
    {
        var ann = BuildAnnotation(AnnotationType.Line,
            new { x1 = 0.0, y1 = 0.0, x2 = 100.0, y2 = 0.0 });

        Assert.False(_sut.HitTest(ann, px: 50, py: 100, tolerance: 5));
    }

    // ------------------------------------------------------------------
    // HitTest — Rectangle
    // ------------------------------------------------------------------
    [Fact]
    public void HitTest_Rectangle_InsideBounds_ReturnsTrue()
    {
        var ann = BuildAnnotation(AnnotationType.Rectangle,
            new { x = 10.0, y = 10.0, width = 100.0, height = 80.0 });

        Assert.True(_sut.HitTest(ann, px: 60, py: 50, tolerance: 5));
    }

    [Fact]
    public void HitTest_Rectangle_OutsideBounds_ReturnsFalse()
    {
        var ann = BuildAnnotation(AnnotationType.Rectangle,
            new { x = 10.0, y = 10.0, width = 100.0, height = 80.0 });

        Assert.False(_sut.HitTest(ann, px: 200, py: 200, tolerance: 5));
    }

    // ------------------------------------------------------------------
    // DeleteAnnotationAsync
    // ------------------------------------------------------------------
    [Fact]
    public async Task DeleteAnnotationAsync_CallsRepository()
    {
        _repoMock.Setup(r => r.DeleteAsync(7)).Returns(Task.CompletedTask);

        await _sut.DeleteAnnotationAsync(7);

        _repoMock.Verify(r => r.DeleteAsync(7), Times.Once);
    }

    // ------------------------------------------------------------------
    // ClearAllAnnotationsAsync
    // ------------------------------------------------------------------
    [Fact]
    public async Task ClearAllAnnotationsAsync_CallsRepositoryDeleteAll()
    {
        _repoMock.Setup(r => r.DeleteAllForFileAsync(99)).Returns(Task.CompletedTask);

        await _sut.ClearAllAnnotationsAsync(99);

        _repoMock.Verify(r => r.DeleteAllForFileAsync(99), Times.Once);
    }

    // ------------------------------------------------------------------
    // UpdateLabelAsync — missing annotation
    // ------------------------------------------------------------------
    [Fact]
    public async Task UpdateLabelAsync_NonExistentId_ThrowsKeyNotFound()
    {
        _repoMock.Setup(r => r.GetByIdAsync(999)).ReturnsAsync((Annotation?)null);

        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => _sut.UpdateLabelAsync(999, "new label"));
    }

    // ------------------------------------------------------------------
    // Helpers
    // ------------------------------------------------------------------
    private static Annotation BuildAnnotation(AnnotationType type, object data) =>
        new()
        {
            Id             = 1,
            DicomFileId    = 1,
            AnnotationType = type,
            Data           = JsonSerializer.Serialize(data),
            Color          = "#FFFF00"
        };
}
