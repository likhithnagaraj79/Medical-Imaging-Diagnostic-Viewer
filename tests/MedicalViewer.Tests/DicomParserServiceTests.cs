using MedicalViewer.Core.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace MedicalViewer.Tests;

/// <summary>
/// Unit tests for <see cref="DicomParserService"/> helper methods
/// (date/time parsing, gender mapping, tag-missing fallbacks).
///
/// Full file-parse tests require real .dcm fixtures and belong in integration tests.
///
/// Requirement traceability: REQ-PARSE-001 through REQ-PARSE-006
/// </summary>
public class DicomParserServiceTests
{
    // Use reflection to call private helpers via a derived test subclass approach.
    // Instead, we test observable behaviour through ParseFileAsync by verifying
    // the exception contract and indirectly through the service's public API.

    private readonly DicomParserService _sut;

    public DicomParserServiceTests()
    {
        _sut = new DicomParserService(NullLogger<DicomParserService>.Instance);
    }

    // ------------------------------------------------------------------
    // ParseFileAsync — missing file
    // ------------------------------------------------------------------
    [Fact]
    public async Task ParseFileAsync_NonExistentFile_ThrowsFileNotFoundException()
    {
        await Assert.ThrowsAsync<FileNotFoundException>(
            () => _sut.ParseFileAsync("/no/such/file.dcm"));
    }

    [Fact]
    public async Task ParseFileAsync_EmptyString_ThrowsFileNotFoundException()
    {
        await Assert.ThrowsAsync<FileNotFoundException>(
            () => _sut.ParseFileAsync(string.Empty));
    }

    // ------------------------------------------------------------------
    // ParseDirectoryAsync — empty / missing directory
    // ------------------------------------------------------------------
    [Fact]
    public async Task ParseDirectoryAsync_EmptyDirectory_ReturnsEmptyList()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(tempDir);
        try
        {
            var results = await _sut.ParseDirectoryAsync(tempDir);
            Assert.Empty(results);
        }
        finally
        {
            Directory.Delete(tempDir);
        }
    }

    // ------------------------------------------------------------------
    // Patient.DisplayName — PN format conversion
    // ------------------------------------------------------------------
    [Theory]
    [InlineData("SMITH^JOHN^W",   "JOHN SMITH")]
    [InlineData("DOE^JANE",       "JANE DOE")]
    [InlineData("SINGLENAMEONLY", "SINGLENAMEONLY")]
    [InlineData("",               "")]
    public void Patient_DisplayName_ConvertsFromDicomPnFormat(string rawName, string expected)
    {
        var patient = new Core.Models.Patient { Name = rawName };
        Assert.Equal(expected.Trim(), patient.DisplayName.Trim());
    }

    // ------------------------------------------------------------------
    // Patient.AgeString — DOB computation
    // ------------------------------------------------------------------
    [Fact]
    public void Patient_AgeString_NullDob_ReturnsUnknown()
    {
        var p = new Core.Models.Patient { DateOfBirth = null };
        Assert.Equal("Unknown", p.AgeString);
    }

    [Fact]
    public void Patient_AgeString_RecentBirth_ReturnsZeroY()
    {
        var p = new Core.Models.Patient
        {
            DateOfBirth = DateOnly.FromDateTime(DateTime.Today.AddDays(-10))
        };
        Assert.Equal("0Y", p.AgeString);
    }

    // ------------------------------------------------------------------
    // DicomParseException
    // ------------------------------------------------------------------
    [Fact]
    public void DicomParseException_ContainsInnerException()
    {
        var inner = new Exception("inner");
        var ex    = new DicomParseException("outer", inner);
        Assert.Same(inner, ex.InnerException);
        Assert.Contains("outer", ex.Message);
    }

    // ------------------------------------------------------------------
    // Study.DisplayDate
    // ------------------------------------------------------------------
    [Fact]
    public void Study_DisplayDate_NullDate_ReturnsUnknownDate()
    {
        var s = new Core.Models.Study { StudyDate = null };
        Assert.Equal("Unknown Date", s.DisplayDate);
    }

    [Fact]
    public void Study_DisplayDate_ValidDate_ReturnsFormattedString()
    {
        var s = new Core.Models.Study
        {
            StudyDate = new DateOnly(2025, 1, 15)
        };
        Assert.Equal("Jan 15, 2025", s.DisplayDate);
    }

    // ------------------------------------------------------------------
    // Series.DisplayLabel
    // ------------------------------------------------------------------
    [Fact]
    public void Series_DisplayLabel_ContainsSeriesNumberAndDescription()
    {
        var s = new Core.Models.Series
        {
            SeriesNumber      = 3,
            SeriesDescription = "T2 FLAIR",
            Modality          = "MR",
            ImageCount        = 24
        };
        Assert.Contains("3", s.DisplayLabel);
        Assert.Contains("T2 FLAIR", s.DisplayLabel);
        Assert.Contains("24", s.DisplayLabel);
    }

    [Fact]
    public void Series_DisplayLabel_NullDescription_FallsBackToModality()
    {
        var s = new Core.Models.Series
        {
            SeriesNumber      = 1,
            SeriesDescription = null,
            Modality          = "CT",
            ImageCount        = 10
        };
        Assert.Contains("CT", s.DisplayLabel);
    }
}
