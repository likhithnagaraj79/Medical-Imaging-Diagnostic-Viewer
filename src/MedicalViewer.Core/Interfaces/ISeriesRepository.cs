using MedicalViewer.Core.Models;

namespace MedicalViewer.Core.Interfaces;

public interface ISeriesRepository
{
    Task<Series?> GetByIdAsync(int id);
    Task<Series?> GetByUidAsync(string seriesInstanceUid);
    Task<IEnumerable<Series>> GetByStudyIdAsync(int studyId);
    Task<int> CreateAsync(Series series);
    Task UpdateAsync(Series series);
    Task DeleteAsync(int id);
    Task IncrementImageCountAsync(int seriesId);
}
