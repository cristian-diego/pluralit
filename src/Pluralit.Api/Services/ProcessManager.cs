using System.Text.Json;
using System.Threading.Channels;
using Pluralit.Api.Data;
using Pluralit.Api.Models;
using Pluralit.Api.Models.Dtos;
using Pluralit.Api.Models.Entities;

namespace Pluralit.Api.Services;

public class ProcessManager : IProcessManager
{
    private readonly IProcessRepository _repository;
    private readonly ChannelWriter<ProcessWorkItem> _channelWriter;
    private readonly ProcessConcurrencyState _concurrencyState;
    private readonly ILogger<ProcessManager> _logger;

    public ProcessManager(
        IProcessRepository repository,
        ChannelWriter<ProcessWorkItem> channelWriter,
        ProcessConcurrencyState concurrencyState,
        ILogger<ProcessManager> logger)
    {
        _repository = repository;
        _channelWriter = channelWriter;
        _concurrencyState = concurrencyState;
        _logger = logger;
    }

    public async Task<ProcessResponse> StartAsync(StartProcessRequest request)
    {
        var fullPath = Path.GetFullPath(request.FolderPath);
        if (!Directory.Exists(fullPath))
            throw new ArgumentException($"Folder not found: {fullPath}");

        var txtFiles = Directory.GetFiles(fullPath, "*.txt");
        if (txtFiles.Length == 0)
            throw new ArgumentException($"No .txt files found in: {fullPath}");

        var entity = await _repository.CreateAsync(fullPath, request.BatchSize);
        entity.TotalFiles = txtFiles.Length;
        await _repository.UpdateStatusAsync(entity.Id, ProcessStatus.Running);

        _concurrencyState.RegisterProcess(entity.Id);

        var workItem = new ProcessWorkItem(entity.Id, fullPath, request.BatchSize);
        await _channelWriter.WriteAsync(workItem);

        _logger.LogInformation("Process {ProcessId} started with {FileCount} files", entity.Id, txtFiles.Length);

        entity.Status = ProcessStatus.Running;
        entity.TotalFiles = txtFiles.Length;
        return MapToResponse(entity);
    }

    public async Task<ProcessResponse> StopAsync(Guid processId)
    {
        var entity = await GetEntityOrThrow(processId);
        ValidateTransition(entity.Status, ProcessStatus.Stopped);

        _concurrencyState.CancelProcess(processId);
        await _repository.UpdateStatusAsync(processId, ProcessStatus.Stopped);
        entity.Status = ProcessStatus.Stopped;

        _logger.LogInformation("Process {ProcessId} stopped", processId);
        return MapToResponse(entity);
    }

    public async Task<ProcessResponse> PauseAsync(Guid processId)
    {
        var entity = await GetEntityOrThrow(processId);
        ValidateTransition(entity.Status, ProcessStatus.Paused);

        _concurrencyState.PauseProcess(processId);
        await _repository.UpdateStatusAsync(processId, ProcessStatus.Paused);
        entity.Status = ProcessStatus.Paused;

        _logger.LogInformation("Process {ProcessId} paused", processId);
        return MapToResponse(entity);
    }

    public async Task<ProcessResponse> ResumeAsync(Guid processId)
    {
        var entity = await GetEntityOrThrow(processId);
        if (entity.Status != ProcessStatus.Paused)
            throw new InvalidOperationException($"Cannot resume process in {entity.Status} state. Only Paused processes can be resumed.");

        _concurrencyState.ResumeProcess(processId);
        await _repository.UpdateStatusAsync(processId, ProcessStatus.Running);
        entity.Status = ProcessStatus.Running;

        _logger.LogInformation("Process {ProcessId} resumed", processId);
        return MapToResponse(entity);
    }

    public async Task<ProcessResponse> GetStatusAsync(Guid processId)
    {
        var entity = await GetEntityOrThrow(processId);
        return MapToResponse(entity);
    }

    public async Task<List<ProcessResponse>> ListAllAsync()
    {
        var entities = await _repository.GetAllAsync();
        return entities.Select(MapToResponse).ToList();
    }

    public async Task<ProcessResponse> GetResultsAsync(Guid processId)
    {
        var entity = await GetEntityOrThrow(processId);
        if (entity.Status != ProcessStatus.Completed)
            throw new InvalidOperationException($"Results not available. Process is in {entity.Status} state.");

        return MapToResponse(entity);
    }

    private async Task<ProcessEntity> GetEntityOrThrow(Guid processId)
    {
        var entity = await _repository.GetByIdAsync(processId);
        if (entity is null)
            throw new KeyNotFoundException($"Process {processId} not found.");
        return entity;
    }

    private static void ValidateTransition(ProcessStatus current, ProcessStatus target)
    {
        var valid = (current, target) switch
        {
            (ProcessStatus.Pending, ProcessStatus.Running) => true,
            (ProcessStatus.Pending, ProcessStatus.Stopped) => true,
            (ProcessStatus.Running, ProcessStatus.Paused) => true,
            (ProcessStatus.Running, ProcessStatus.Completed) => true,
            (ProcessStatus.Running, ProcessStatus.Failed) => true,
            (ProcessStatus.Running, ProcessStatus.Stopped) => true,
            (ProcessStatus.Paused, ProcessStatus.Running) => true,
            (ProcessStatus.Paused, ProcessStatus.Stopped) => true,
            _ => false
        };

        if (!valid)
            throw new InvalidOperationException(
                $"Invalid state transition from {current} to {target}.");
    }

    private static ProcessResponse MapToResponse(ProcessEntity entity)
    {
        var percentage = entity.TotalFiles > 0
            ? Math.Round((double)entity.ProcessedFiles / entity.TotalFiles * 100, 1)
            : 0;

        AnalysisResultsDto? results = null;
        if (entity.FileResults.Count > 0)
        {
            var allWordFreqs = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            long totalWords = 0, totalLines = 0, totalChars = 0;

            foreach (var fr in entity.FileResults)
            {
                totalWords += fr.WordCount;
                totalLines += fr.LineCount;
                totalChars += fr.CharCount;

                var topWords = JsonSerializer.Deserialize<Dictionary<string, int>>(fr.TopWordsJson)
                    ?? new Dictionary<string, int>();
                foreach (var (word, count) in topWords)
                {
                    allWordFreqs[word] = allWordFreqs.GetValueOrDefault(word) + count;
                }
            }

            var mostFrequent = allWordFreqs
                .OrderByDescending(kv => kv.Value)
                .Take(10)
                .Select(kv => kv.Key)
                .ToList();

            results = new AnalysisResultsDto(
                totalWords, totalLines, totalChars,
                mostFrequent,
                entity.FileResults.Select(f => f.FileName).ToList());
        }

        return new ProcessResponse(
            entity.Id,
            entity.Status.ToString().ToUpperInvariant(),
            new ProgressInfo(entity.TotalFiles, entity.ProcessedFiles, percentage),
            entity.StartedAt,
            entity.CompletedAt,
            results);
    }
}
