using MedicalViewer.Core.Models;

namespace MedicalViewer.Core.Interfaces;

public interface IDicomFileRepository
{
    Task<DicomFile?> GetByIdAsync(int id);
    Task<DicomFile?> GetBySopUidAsync(string sopInstanceUid);
    Task<IEnumerable<DicomFile>> GetBySeriesIdAsync(int seriesId);
    Task<int> CreateAsync(DicomFile file);
    Task UpdateAsync(DicomFile file);
    Task DeleteAsync(int id);
    Task<bool> ExistsBySopUidAsync(string sopInstanceUid);
}
