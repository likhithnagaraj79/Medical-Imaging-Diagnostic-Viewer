using MedicalViewer.Core.Models;

namespace MedicalViewer.Core.Interfaces;

public interface IAnnotationRepository
{
    Task<Annotation?> GetByIdAsync(int id);
    Task<IEnumerable<Annotation>> GetByDicomFileAsync(int dicomFileId, int? frameIndex = null);
    Task<int> CreateAsync(Annotation annotation);
    Task UpdateAsync(Annotation annotation);
    Task DeleteAsync(int id);
    Task DeleteAllForFileAsync(int dicomFileId);
}
