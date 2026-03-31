using Dapper;
using MedicalViewer.Core.Interfaces;
using MedicalViewer.Core.Models;

namespace MedicalViewer.Data.Repositories;

public class AnnotationRepository : IAnnotationRepository
{
    private readonly DatabaseConnection _db;

    public AnnotationRepository(DatabaseConnection db) => _db = db;

    public async Task<Annotation?> GetByIdAsync(int id)
    {
        using var conn = await _db.CreateConnectionAsync();
        return await conn.QuerySingleOrDefaultAsync<Annotation>(
            "SELECT * FROM annotations WHERE id = @id", new { id });
    }

    public async Task<IEnumerable<Annotation>> GetByDicomFileAsync(int dicomFileId, int? frameIndex = null)
    {
        using var conn = await _db.CreateConnectionAsync();
        if (frameIndex.HasValue)
        {
            const string sql = """
                SELECT * FROM annotations
                WHERE dicom_file_id = @dicomFileId AND frame_index = @frameIndex
                ORDER BY created_at
                """;
            return await conn.QueryAsync<Annotation>(sql, new { dicomFileId, frameIndex });
        }
        else
        {
            const string sql = """
                SELECT * FROM annotations
                WHERE dicom_file_id = @dicomFileId
                ORDER BY frame_index, created_at
                """;
            return await conn.QueryAsync<Annotation>(sql, new { dicomFileId });
        }
    }

    public async Task<int> CreateAsync(Annotation annotation)
    {
        using var conn = await _db.CreateConnectionAsync();
        const string sql = """
            INSERT INTO annotations
                (dicom_file_id, frame_index, annotation_type, data, color, label, created_by, created_at, updated_at)
            VALUES
                (@DicomFileId, @FrameIndex, @AnnotationType::text, @Data::jsonb, @Color, @Label, @CreatedBy, NOW(), NOW())
            RETURNING id
            """;
        return await conn.ExecuteScalarAsync<int>(sql, new
        {
            annotation.DicomFileId,
            annotation.FrameIndex,
            AnnotationType = annotation.AnnotationType.ToString(),
            annotation.Data,
            annotation.Color,
            annotation.Label,
            annotation.CreatedBy
        });
    }

    public async Task UpdateAsync(Annotation annotation)
    {
        using var conn = await _db.CreateConnectionAsync();
        const string sql = """
            UPDATE annotations
            SET data       = @Data::jsonb,
                color      = @Color,
                label      = @Label,
                updated_at = NOW()
            WHERE id = @Id
            """;
        await conn.ExecuteAsync(sql, new
        {
            annotation.Id,
            annotation.Data,
            annotation.Color,
            annotation.Label
        });
    }

    public async Task DeleteAsync(int id)
    {
        using var conn = await _db.CreateConnectionAsync();
        await conn.ExecuteAsync("DELETE FROM annotations WHERE id = @id", new { id });
    }

    public async Task DeleteAllForFileAsync(int dicomFileId)
    {
        using var conn = await _db.CreateConnectionAsync();
        await conn.ExecuteAsync(
            "DELETE FROM annotations WHERE dicom_file_id = @dicomFileId",
            new { dicomFileId });
    }
}
