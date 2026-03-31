using MedicalViewer.Core.Models;

namespace MedicalViewer.Core.Interfaces;

public interface IStudyRepository
{
    Task<Study?> GetByIdAsync(int id);
    Task<Study?> GetByUidAsync(string studyInstanceUid);
    Task<IEnumerable<Study>> GetByPatientIdAsync(int patientId);
    Task<int> CreateAsync(Study study);
    Task UpdateAsync(Study study);
    Task DeleteAsync(int id);
}
