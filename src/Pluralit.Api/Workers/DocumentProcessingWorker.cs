using System.Text.Json;
using System.Threading.Channels;
using Pluralit.Api.Data;
using Pluralit.Api.Models;
using Pluralit.Api.Models.Entities;
using Pluralit.Api.Services;

namespace Pluralit.Api.Workers;

public class DocumentProcessingWorker : BackgroundService
{
    private readonly ChannelReader<ProcessWorkItem> _channelReader;
    private readonly ProcessConcurrencyState _concurrencyState;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<DocumentProcessingWorker> _logger;

    public DocumentProcessingWorker(
        ChannelReader<ProcessWorkItem> channelReader,
        ProcessConcurrencyState concurrencyState,
        IServiceScopeFactory scopeFactory,
        ILogger<DocumentProcessingWorker> logger)
    {
        _channelReader = channelReader;
        _concurrencyState = concurrencyState;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("DocumentProcessingWorker started");

        await foreach (var workItem in _channelReader.ReadAllAsync(stoppingToken))
        {
            _ = Task.Run(() => ProcessWorkItemAsync(workItem, stoppingToken), stoppingToken);
        }
    }

    private async Task ProcessWorkItemAsync(ProcessWorkItem workItem, CancellationToken appToken)
    {
        var processId = workItem.ProcessId;

        if (!_concurrencyState.CancellationTokens.TryGetValue(processId, out var processCts))
        {
            _logger.LogWarning("No CancellationTokenSource found for process {ProcessId}", processId);
            return;
        }

        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(processCts.Token, appToken);
        var cancellationToken = linkedCts.Token;

        try
        {
            var files = Directory.GetFiles(workItem.FolderPath, "*.txt");
            var processedCount = 0;

            using var scope = _scopeFactory.CreateScope();
            var repository = scope.ServiceProvider.GetRequiredService<IProcessRepository>();
            var analyzer = scope.ServiceProvider.GetRequiredService<IDocumentAnalyzer>();

            // Update total files count
            var entity = await repository.GetByIdAsync(processId);
            if (entity is not null && entity.TotalFiles != files.Length)
            {
                entity.TotalFiles = files.Length;
                await repository.UpdateProgressAsync(processId, 0);
            }

            foreach (var batch in files.Chunk(workItem.BatchSize))
            {
                cancellationToken.ThrowIfCancellationRequested();

                // Check pause handle — blocks if paused
                if (_concurrencyState.PauseHandles.TryGetValue(processId, out var pauseHandle))
                {
                    pauseHandle.Wait(cancellationToken);
                }

                var tasks = batch.Select(f => analyzer.AnalyzeFileAsync(f, cancellationToken));
                var results = await Task.WhenAll(tasks);

                foreach (var result in results)
                {
                    var fileResult = new FileResultEntity
                    {
                        Id = Guid.NewGuid(),
                        ProcessId = processId,
                        FileName = result.FileName,
                        WordCount = result.WordCount,
                        LineCount = result.LineCount,
                        CharCount = result.CharCount,
                        TopWordsJson = JsonSerializer.Serialize(result.WordFrequencies)
                    };

                    await repository.AddFileResultAsync(fileResult);
                }

                processedCount += results.Length;
                await repository.UpdateProgressAsync(processId, processedCount);

                _logger.LogInformation(
                    "Process {ProcessId}: {Processed}/{Total} files",
                    processId, processedCount, files.Length);
            }

            await repository.SetCompletedAsync(processId);
            _logger.LogInformation("Process {ProcessId} completed successfully", processId);
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("Process {ProcessId} was cancelled", processId);
            using var scope = _scopeFactory.CreateScope();
            var repository = scope.ServiceProvider.GetRequiredService<IProcessRepository>();
            await repository.UpdateStatusAsync(processId, ProcessStatus.Stopped);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Process {ProcessId} failed", processId);
            using var scope = _scopeFactory.CreateScope();
            var repository = scope.ServiceProvider.GetRequiredService<IProcessRepository>();
            await repository.UpdateStatusAsync(processId, ProcessStatus.Failed, ex.Message);
        }
        finally
        {
            _concurrencyState.Cleanup(processId);
        }
    }
}
