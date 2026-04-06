using Pluralit.Api.Models;
using Pluralit.Api.Models.Entities;

namespace Pluralit.Api.Data;

public interface IProcessRepository
{
    Task<ProcessEntity> CreateAsync(string folderPath, int batchSize);
    Task<ProcessEntity?> GetByIdAsync(Guid id);
    Task<List<ProcessEntity>> GetAllAsync();
    Task UpdateStatusAsync(Guid id, ProcessStatus status, string? errorMessage = null);
    Task UpdateProgressAsync(Guid id, int processedFiles);
    Task SetCompletedAsync(Guid id);
    Task AddFileResultAsync(FileResultEntity fileResult);
    Task<List<FileResultEntity>> GetFileResultsAsync(Guid processId);
}
