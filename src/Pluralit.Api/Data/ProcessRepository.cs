using Microsoft.EntityFrameworkCore;
using Pluralit.Api.Models;
using Pluralit.Api.Models.Entities;

namespace Pluralit.Api.Data;

public class ProcessRepository : IProcessRepository
{
    private readonly AppDbContext _db;

    public ProcessRepository(AppDbContext db)
    {
        _db = db;
    }

    public async Task<ProcessEntity> CreateAsync(string folderPath, int batchSize)
    {
        var entity = new ProcessEntity
        {
            Id = Guid.NewGuid(),
            Status = ProcessStatus.Pending,
            FolderPath = folderPath,
            BatchSize = batchSize,
            StartedAt = DateTime.UtcNow
        };

        _db.Processes.Add(entity);
        await _db.SaveChangesAsync();
        return entity;
    }

    public async Task<ProcessEntity?> GetByIdAsync(Guid id)
    {
        return await _db.Processes
            .Include(p => p.FileResults)
            .FirstOrDefaultAsync(p => p.Id == id);
    }

    public async Task<List<ProcessEntity>> GetAllAsync()
    {
        return await _db.Processes
            .OrderByDescending(p => p.StartedAt)
            .ToListAsync();
    }

    public async Task UpdateStatusAsync(Guid id, ProcessStatus status, string? errorMessage = null)
    {
        var entity = await _db.Processes.FindAsync(id);
        if (entity is null) return;

        entity.Status = status;
        if (errorMessage is not null)
            entity.ErrorMessage = errorMessage;

        await _db.SaveChangesAsync();
    }

    public async Task UpdateProgressAsync(Guid id, int processedFiles)
    {
        var entity = await _db.Processes.FindAsync(id);
        if (entity is null) return;

        entity.ProcessedFiles = processedFiles;
        await _db.SaveChangesAsync();
    }

    public async Task SetCompletedAsync(Guid id)
    {
        var entity = await _db.Processes.FindAsync(id);
        if (entity is null) return;

        entity.Status = ProcessStatus.Completed;
        entity.CompletedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
    }

    public async Task AddFileResultAsync(FileResultEntity fileResult)
    {
        _db.FileResults.Add(fileResult);
        await _db.SaveChangesAsync();
    }

    public async Task<List<FileResultEntity>> GetFileResultsAsync(Guid processId)
    {
        return await _db.FileResults
            .Where(f => f.ProcessId == processId)
            .ToListAsync();
    }
}
