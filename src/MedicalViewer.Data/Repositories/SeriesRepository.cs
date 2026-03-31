using Dapper;
using MedicalViewer.Core.Interfaces;
using MedicalViewer.Core.Models;

namespace MedicalViewer.Data.Repositories;

public class SeriesRepository : ISeriesRepository
{
    private readonly DatabaseConnection _db;

    public SeriesRepository(DatabaseConnection db) => _db = db;

    public async Task<Series?> GetByIdAsync(int id)
    {
        using var conn = await _db.CreateConnectionAsync();
        return await conn.QuerySingleOrDefaultAsync<Series>(
            "SELECT * FROM series WHERE id = @id", new { id });
    }

    public async Task<Series?> GetByUidAsync(string seriesInstanceUid)
    {
        using var conn = await _db.CreateConnectionAsync();
        return await conn.QuerySingleOrDefaultAsync<Series>(
            "SELECT * FROM series WHERE series_instance_uid = @seriesInstanceUid",
            new { seriesInstanceUid });
    }

    public async Task<IEnumerable<Series>> GetByStudyIdAsync(int studyId)
    {
        using var conn = await _db.CreateConnectionAsync();
        const string sql = """
            SELECT * FROM series
            WHERE study_id = @studyId
            ORDER BY series_number, id
            """;
        return await conn.QueryAsync<Series>(sql, new { studyId });
    }

    public async Task<int> CreateAsync(Series series)
    {
        using var conn = await _db.CreateConnectionAsync();
        const string sql = """
            INSERT INTO series
                (series_instance_uid, study_id, series_number, series_description,
                 modality, body_part_examined, image_count, created_at, updated_at)
            VALUES
                (@SeriesInstanceUid, @StudyId, @SeriesNumber, @SeriesDescription,
                 @Modality, @BodyPartExamined, @ImageCount, NOW(), NOW())
            ON CONFLICT (series_instance_uid) DO UPDATE
                SET series_description = EXCLUDED.series_description,
                    image_count        = EXCLUDED.image_count,
                    updated_at         = NOW()
            RETURNING id
            """;
        return await conn.ExecuteScalarAsync<int>(sql, series);
    }

    public async Task UpdateAsync(Series series)
    {
        using var conn = await _db.CreateConnectionAsync();
        const string sql = """
            UPDATE series
            SET series_description = @SeriesDescription,
                image_count        = @ImageCount,
                updated_at         = NOW()
            WHERE id = @Id
            """;
        await conn.ExecuteAsync(sql, series);
    }

    public async Task DeleteAsync(int id)
    {
        using var conn = await _db.CreateConnectionAsync();
        await conn.ExecuteAsync("DELETE FROM series WHERE id = @id", new { id });
    }

    public async Task IncrementImageCountAsync(int seriesId)
    {
        using var conn = await _db.CreateConnectionAsync();
        await conn.ExecuteAsync(
            "UPDATE series SET image_count = image_count + 1, updated_at = NOW() WHERE id = @seriesId",
            new { seriesId });
    }
}
