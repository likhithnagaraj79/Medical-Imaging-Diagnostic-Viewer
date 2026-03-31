using Dapper;
using MedicalViewer.Core.Interfaces;
using MedicalViewer.Core.Models;

namespace MedicalViewer.Data.Repositories;

public class DicomFileRepository : IDicomFileRepository
{
    private readonly DatabaseConnection _db;

    public DicomFileRepository(DatabaseConnection db) => _db = db;

    public async Task<DicomFile?> GetByIdAsync(int id)
    {
        using var conn = await _db.CreateConnectionAsync();
        return await conn.QuerySingleOrDefaultAsync<DicomFile>(
            "SELECT * FROM dicom_files WHERE id = @id", new { id });
    }

    public async Task<DicomFile?> GetBySopUidAsync(string sopInstanceUid)
    {
        using var conn = await _db.CreateConnectionAsync();
        return await conn.QuerySingleOrDefaultAsync<DicomFile>(
            "SELECT * FROM dicom_files WHERE sop_instance_uid = @sopInstanceUid",
            new { sopInstanceUid });
    }

    public async Task<IEnumerable<DicomFile>> GetBySeriesIdAsync(int seriesId)
    {
        using var conn = await _db.CreateConnectionAsync();
        const string sql = """
            SELECT * FROM dicom_files
            WHERE series_id = @seriesId
            ORDER BY instance_number, id
            """;
        return await conn.QueryAsync<DicomFile>(sql, new { seriesId });
    }

    public async Task<int> CreateAsync(DicomFile file)
    {
        using var conn = await _db.CreateConnectionAsync();
        const string sql = """
            INSERT INTO dicom_files
                (sop_instance_uid, sop_class_uid, series_id, file_path, instance_number,
                 rows, columns, bits_allocated, bits_stored,
                 pixel_spacing_row, pixel_spacing_col, slice_location,
                 window_center, window_width, rescale_intercept, rescale_slope,
                 photometric_interp, created_at)
            VALUES
                (@SopInstanceUid, @SopClassUid, @SeriesId, @FilePath, @InstanceNumber,
                 @Rows, @Columns, @BitsAllocated, @BitsStored,
                 @PixelSpacingRow, @PixelSpacingCol, @SliceLocation,
                 @WindowCenter, @WindowWidth, @RescaleIntercept, @RescaleSlope,
                 @PhotometricInterpretation, NOW())
            ON CONFLICT (sop_instance_uid) DO UPDATE
                SET file_path  = EXCLUDED.file_path,
                    updated_at = NOW()
            RETURNING id
            """;
        return await conn.ExecuteScalarAsync<int>(sql, file);
    }

    public async Task UpdateAsync(DicomFile file)
    {
        using var conn = await _db.CreateConnectionAsync();
        const string sql = """
            UPDATE dicom_files
            SET file_path       = @FilePath,
                window_center   = @WindowCenter,
                window_width    = @WindowWidth
            WHERE id = @Id
            """;
        await conn.ExecuteAsync(sql, file);
    }

    public async Task DeleteAsync(int id)
    {
        using var conn = await _db.CreateConnectionAsync();
        await conn.ExecuteAsync("DELETE FROM dicom_files WHERE id = @id", new { id });
    }

    public async Task<bool> ExistsBySopUidAsync(string sopInstanceUid)
    {
        using var conn = await _db.CreateConnectionAsync();
        return await conn.ExecuteScalarAsync<bool>(
            "SELECT EXISTS(SELECT 1 FROM dicom_files WHERE sop_instance_uid = @sopInstanceUid)",
            new { sopInstanceUid });
    }
}
