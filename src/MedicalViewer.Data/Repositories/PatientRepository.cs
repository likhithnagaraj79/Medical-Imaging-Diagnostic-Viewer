using Dapper;
using MedicalViewer.Core.Interfaces;
using MedicalViewer.Core.Models;

namespace MedicalViewer.Data.Repositories;

public class PatientRepository : IPatientRepository
{
    private readonly DatabaseConnection _db;

    public PatientRepository(DatabaseConnection db) => _db = db;

    public async Task<Patient?> GetByIdAsync(int id)
    {
        using var conn = await _db.CreateConnectionAsync();
        const string sql = "SELECT * FROM patients WHERE id = @id";
        return await conn.QuerySingleOrDefaultAsync<Patient>(sql, new { id });
    }

    public async Task<Patient?> GetByPatientIdAsync(string patientId)
    {
        using var conn = await _db.CreateConnectionAsync();
        const string sql = "SELECT * FROM patients WHERE patient_id = @patientId";
        return await conn.QuerySingleOrDefaultAsync<Patient>(sql, new { patientId });
    }

    public async Task<IEnumerable<Patient>> SearchAsync(string query, int limit = 50)
    {
        using var conn = await _db.CreateConnectionAsync();
        const string sql = """
            SELECT * FROM patients
            WHERE patient_id ILIKE @q
               OR name       ILIKE @q
            ORDER BY name
            LIMIT @limit
            """;
        return await conn.QueryAsync<Patient>(sql, new { q = $"%{query}%", limit });
    }

    public async Task<IEnumerable<Patient>> GetAllAsync(int page = 1, int pageSize = 100)
    {
        using var conn = await _db.CreateConnectionAsync();
        const string sql = """
            SELECT * FROM patients
            ORDER BY name
            LIMIT @pageSize OFFSET @offset
            """;
        return await conn.QueryAsync<Patient>(sql, new { pageSize, offset = (page - 1) * pageSize });
    }

    public async Task<int> CreateAsync(Patient patient)
    {
        using var conn = await _db.CreateConnectionAsync();
        const string sql = """
            INSERT INTO patients (patient_id, name, date_of_birth, gender, issuer_of_pid, created_at, updated_at)
            VALUES (@PatientId, @Name, @DateOfBirth, @Gender, @IssuerOfPatientId, NOW(), NOW())
            ON CONFLICT (patient_id) DO UPDATE
                SET name         = EXCLUDED.name,
                    date_of_birth = EXCLUDED.date_of_birth,
                    gender        = EXCLUDED.gender,
                    updated_at    = NOW()
            RETURNING id
            """;
        return await conn.ExecuteScalarAsync<int>(sql, patient);
    }

    public async Task UpdateAsync(Patient patient)
    {
        using var conn = await _db.CreateConnectionAsync();
        const string sql = """
            UPDATE patients
            SET name          = @Name,
                date_of_birth = @DateOfBirth,
                gender        = @Gender,
                updated_at    = NOW()
            WHERE id = @Id
            """;
        await conn.ExecuteAsync(sql, patient);
    }

    public async Task DeleteAsync(int id)
    {
        using var conn = await _db.CreateConnectionAsync();
        await conn.ExecuteAsync("DELETE FROM patients WHERE id = @id", new { id });
    }
}
