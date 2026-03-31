using FellowOakDicom;
using FellowOakDicom.Imaging;
using Microsoft.Extensions.Logging;
using MedicalViewer.Core.Models;

namespace MedicalViewer.Core.Services;

/// <summary>
/// Parses DICOM files using fo-dicom and maps metadata to domain models.
/// Handles tag-missing gracefully — missing optional tags return null rather than throwing.
/// </summary>
public class DicomParserService
{
    private readonly ILogger<DicomParserService> _logger;

    public DicomParserService(ILogger<DicomParserService> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Parses a DICOM file and returns the full hierarchy:
    /// Patient → Study → Series → DicomFile (metadata only, no pixel data).
    /// </summary>
    public async Task<DicomParseResult> ParseFileAsync(string filePath)
    {
        if (!File.Exists(filePath))
            throw new FileNotFoundException($"DICOM file not found: {filePath}");

        try
        {
            var dataset = await FellowOakDicom.DicomFile.OpenAsync(filePath);
            return ExtractHierarchy(dataset.Dataset, filePath);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to parse DICOM file: {Path}", filePath);
            throw new DicomParseException($"Cannot parse DICOM file '{filePath}': {ex.Message}", ex);
        }
    }

    /// <summary>Parses all .dcm files in a directory (non-recursive by default).</summary>
    public async Task<IEnumerable<DicomParseResult>> ParseDirectoryAsync(
        string directory,
        bool recursive = false,
        IProgress<int>? progress = null)
    {
        var searchOption = recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
        var files = Directory.GetFiles(directory, "*.dcm", searchOption)
                             .Concat(Directory.GetFiles(directory, "*.DCM", searchOption))
                             .Distinct()
                             .ToArray();

        var results = new List<DicomParseResult>();
        for (int i = 0; i < files.Length; i++)
        {
            try
            {
                var result = await ParseFileAsync(files[i]);
                results.Add(result);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Skipping unparseable file: {File}", files[i]);
            }
            progress?.Report((int)((double)(i + 1) / files.Length * 100));
        }

        return results;
    }

    // ------------------------------------------------------------------
    // Private extraction methods
    // ------------------------------------------------------------------
    private DicomParseResult ExtractHierarchy(DicomDataset ds, string filePath)
    {
        var patient = ExtractPatient(ds);
        var study   = ExtractStudy(ds);
        var series  = ExtractSeries(ds);
        var file    = ExtractDicomFile(ds, filePath);

        return new DicomParseResult(patient, study, series, file);
    }

    private Patient ExtractPatient(DicomDataset ds)
    {
        return new Patient
        {
            PatientId  = GetString(ds, DicomTag.PatientID)    ?? $"UNKNOWN-{Guid.NewGuid():N}",
            Name       = GetString(ds, DicomTag.PatientName)  ?? "UNKNOWN^PATIENT",
            DateOfBirth = TryParseDate(GetString(ds, DicomTag.PatientBirthDate)),
            Gender     = TryParseGender(GetString(ds, DicomTag.PatientSex)),
            IssuerOfPatientId = GetString(ds, DicomTag.IssuerOfPatientID)
        };
    }

    private Study ExtractStudy(DicomDataset ds)
    {
        return new Study
        {
            StudyInstanceUid  = GetString(ds, DicomTag.StudyInstanceUID) ?? Guid.NewGuid().ToString(),
            StudyDate         = TryParseDate(GetString(ds, DicomTag.StudyDate)),
            StudyTime         = TryParseTime(GetString(ds, DicomTag.StudyTime)),
            StudyDescription  = GetString(ds, DicomTag.StudyDescription),
            AccessionNumber   = GetString(ds, DicomTag.AccessionNumber),
            ReferringPhysician = GetString(ds, DicomTag.ReferringPhysicianName),
            InstitutionName   = GetString(ds, DicomTag.InstitutionName)
        };
    }

    private Series ExtractSeries(DicomDataset ds)
    {
        return new Series
        {
            SeriesInstanceUid  = GetString(ds, DicomTag.SeriesInstanceUID) ?? Guid.NewGuid().ToString(),
            SeriesNumber       = TryParseInt(GetString(ds, DicomTag.SeriesNumber)),
            SeriesDescription  = GetString(ds, DicomTag.SeriesDescription),
            Modality           = GetString(ds, DicomTag.Modality),
            BodyPartExamined   = GetString(ds, DicomTag.BodyPartExamined)
        };
    }

    private DicomFile ExtractDicomFile(DicomDataset ds, string filePath)
    {
        var wc = TryParseDouble(GetString(ds, DicomTag.WindowCenter));
        var ww = TryParseDouble(GetString(ds, DicomTag.WindowWidth));

        // DICOM allows multiple W/C values; fo-dicom returns the first one as a string
        double? wcVal = wc;
        double? wwVal = ww;

        double pixSpacingRow = 0, pixSpacingCol = 0;
        if (ds.Contains(DicomTag.PixelSpacing))
        {
            var ps = ds.GetValues<double>(DicomTag.PixelSpacing);
            if (ps.Length >= 2) { pixSpacingRow = ps[0]; pixSpacingCol = ps[1]; }
        }

        return new DicomFile
        {
            SopInstanceUid          = GetString(ds, DicomTag.SOPInstanceUID) ?? Guid.NewGuid().ToString(),
            SopClassUid             = GetString(ds, DicomTag.SOPClassUID),
            FilePath                = filePath,
            InstanceNumber          = TryParseInt(GetString(ds, DicomTag.InstanceNumber)),
            Rows                    = TryParseInt(GetString(ds, DicomTag.Rows)),
            Columns                 = TryParseInt(GetString(ds, DicomTag.Columns)),
            BitsAllocated           = (short?)TryParseInt(GetString(ds, DicomTag.BitsAllocated)),
            BitsStored              = (short?)TryParseInt(GetString(ds, DicomTag.BitsStored)),
            PixelSpacingRow         = pixSpacingRow > 0 ? pixSpacingRow : null,
            PixelSpacingCol         = pixSpacingCol > 0 ? pixSpacingCol : null,
            SliceLocation           = TryParseDouble(GetString(ds, DicomTag.SliceLocation)),
            WindowCenter            = wcVal,
            WindowWidth             = wwVal,
            RescaleIntercept        = TryParseDouble(GetString(ds, DicomTag.RescaleIntercept)) ?? 0,
            RescaleSlope            = TryParseDouble(GetString(ds, DicomTag.RescaleSlope)) ?? 1,
            PhotometricInterpretation = GetString(ds, DicomTag.PhotometricInterpretation)
        };
    }

    // ------------------------------------------------------------------
    // Tag helpers — all return null on missing/invalid tag rather than throwing
    // ------------------------------------------------------------------
    private static string? GetString(DicomDataset ds, DicomTag tag)
    {
        try { return ds.GetSingleValueOrDefault<string>(tag, null); }
        catch { return null; }
    }

    private static DateOnly? TryParseDate(string? yyyymmdd)
    {
        if (string.IsNullOrWhiteSpace(yyyymmdd) || yyyymmdd.Length < 8) return null;
        if (DateOnly.TryParseExact(yyyymmdd.Substring(0, 8), "yyyyMMdd", out var d)) return d;
        return null;
    }

    private static TimeOnly? TryParseTime(string? hhmmss)
    {
        if (string.IsNullOrWhiteSpace(hhmmss)) return null;
        string s = hhmmss.PadRight(6, '0').Substring(0, 6);
        if (TimeOnly.TryParseExact(s, "HHmmss", out var t)) return t;
        return null;
    }

    private static int? TryParseInt(string? s)
        => int.TryParse(s, out int v) ? v : null;

    private static double? TryParseDouble(string? s)
        => double.TryParse(s, System.Globalization.NumberStyles.Any,
                           System.Globalization.CultureInfo.InvariantCulture, out double v) ? v : null;

    private static char? TryParseGender(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return 'U';
        return char.ToUpper(s[0]) switch
        {
            'M' => 'M',
            'F' => 'F',
            'O' => 'O',
            _   => 'U'
        };
    }
}

/// <summary>Carries all parsed entities from a single DICOM file.</summary>
public record DicomParseResult(
    Patient Patient,
    Study   Study,
    Series  Series,
    DicomFile DicomFile);

public class DicomParseException : Exception
{
    public DicomParseException(string message, Exception inner) : base(message, inner) { }
}
