using Microsoft.Data.Sqlite;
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
        await SaveWithRetryAsync();
        return entity;
    }

    public async Task<ProcessEntity?> GetByIdAsync(Guid id)
    {
        return await _db.Processes
            .Include(p => p.FileResults)
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == id);
    }

    public async Task<List<ProcessEntity>> GetAllAsync()
    {
        return await _db.Processes
            .AsNoTracking()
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

        await SaveWithRetryAsync();
    }

    public async Task UpdateProgressAsync(Guid id, int processedFiles)
    {
        var entity = await _db.Processes.FindAsync(id);
        if (entity is null) return;

        entity.ProcessedFiles = processedFiles;
        await SaveWithRetryAsync();
    }

    public async Task SetCompletedAsync(Guid id)
    {
        var entity = await _db.Processes.FindAsync(id);
        if (entity is null) return;

        entity.Status = ProcessStatus.Completed;
        entity.CompletedAt = DateTime.UtcNow;
        await SaveWithRetryAsync();
    }

    public async Task AddFileResultAsync(FileResultEntity fileResult)
    {
        _db.FileResults.Add(fileResult);
        await SaveWithRetryAsync();
    }

    public async Task<List<FileResultEntity>> GetFileResultsAsync(Guid processId)
    {
        return await _db.FileResults
            .AsNoTracking()
            .Where(f => f.ProcessId == processId)
            .ToListAsync();
    }

    // SQLite can throw "database is locked" under concurrent writes.
    // Retry with exponential backoff to handle transient lock contention.
    private async Task SaveWithRetryAsync(int maxRetries = 5)
    {
        for (var attempt = 0; attempt <= maxRetries; attempt++)
        {
            try
            {
                await _db.SaveChangesAsync();
                return;
            }
            catch (DbUpdateException ex)
                when (attempt < maxRetries && ex.InnerException is SqliteException { SqliteErrorCode: 5 }) // SQLITE_BUSY
            {
                await Task.Delay(50 * (attempt + 1));
            }
        }
    }
}
