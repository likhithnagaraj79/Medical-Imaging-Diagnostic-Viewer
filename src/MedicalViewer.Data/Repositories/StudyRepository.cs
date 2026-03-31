using Dapper;
using MedicalViewer.Core.Interfaces;
using MedicalViewer.Core.Models;

namespace MedicalViewer.Data.Repositories;

public class StudyRepository : IStudyRepository
{
    private readonly DatabaseConnection _db;

    public StudyRepository(DatabaseConnection db) => _db = db;

    public async Task<Study?> GetByIdAsync(int id)
    {
        using var conn = await _db.CreateConnectionAsync();
        const string sql = "SELECT * FROM studies WHERE id = @id";
        return await conn.QuerySingleOrDefaultAsync<Study>(sql, new { id });
    }

    public async Task<Study?> GetByUidAsync(string studyInstanceUid)
    {
        using var conn = await _db.CreateConnectionAsync();
        const string sql = "SELECT * FROM studies WHERE study_instance_uid = @studyInstanceUid";
        return await conn.QuerySingleOrDefaultAsync<Study>(sql, new { studyInstanceUid });
    }

    public async Task<IEnumerable<Study>> GetByPatientIdAsync(int patientId)
    {
        using var conn = await _db.CreateConnectionAsync();
        const string sql = """
            SELECT * FROM studies
            WHERE patient_id = @patientId
            ORDER BY study_date DESC, id DESC
            """;
        return await conn.QueryAsync<Study>(sql, new { patientId });
    }

    public async Task<int> CreateAsync(Study study)
    {
        using var conn = await _db.CreateConnectionAsync();
        const string sql = """
            INSERT INTO studies
                (study_instance_uid, patient_id, study_date, study_time, study_description,
                 accession_number, referring_physician, institution_name, created_at, updated_at)
            VALUES
                (@StudyInstanceUid, @PatientId, @StudyDate, @StudyTime, @StudyDescription,
                 @AccessionNumber, @ReferringPhysician, @InstitutionName, NOW(), NOW())
            ON CONFLICT (study_instance_uid) DO UPDATE
                SET study_description  = EXCLUDED.study_description,
                    accession_number   = EXCLUDED.accession_number,
                    updated_at         = NOW()
            RETURNING id
            """;
        return await conn.ExecuteScalarAsync<int>(sql, study);
    }

    public async Task UpdateAsync(Study study)
    {
        using var conn = await _db.CreateConnectionAsync();
        const string sql = """
            UPDATE studies
            SET study_description = @StudyDescription,
                accession_number  = @AccessionNumber,
                updated_at        = NOW()
            WHERE id = @Id
            """;
        await conn.ExecuteAsync(sql, study);
    }

    public async Task DeleteAsync(int id)
    {
        using var conn = await _db.CreateConnectionAsync();
        await conn.ExecuteAsync("DELETE FROM studies WHERE id = @id", new { id });
    }
}
