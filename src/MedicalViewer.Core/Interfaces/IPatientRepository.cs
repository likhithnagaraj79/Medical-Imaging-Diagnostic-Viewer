using MedicalViewer.Core.Models;

namespace MedicalViewer.Core.Interfaces;

public interface IPatientRepository
{
    Task<Patient?> GetByIdAsync(int id);
    Task<Patient?> GetByPatientIdAsync(string patientId);
    Task<IEnumerable<Patient>> SearchAsync(string query, int limit = 50);
    Task<IEnumerable<Patient>> GetAllAsync(int page = 1, int pageSize = 100);
    Task<int> CreateAsync(Patient patient);
    Task UpdateAsync(Patient patient);
    Task DeleteAsync(int id);
}
