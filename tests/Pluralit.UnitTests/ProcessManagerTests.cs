using System.Threading.Channels;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Pluralit.Api.Data;
using Pluralit.Api.Models;
using Pluralit.Api.Models.Dtos;
using Pluralit.Api.Models.Entities;
using Pluralit.Api.Services;

namespace Pluralit.UnitTests;

public class ProcessManagerTests : IDisposable
{
    private readonly IProcessRepository _repository;
    private readonly Channel<ProcessWorkItem> _channel;
    private readonly ProcessConcurrencyState _concurrencyState;
    private readonly ProcessManager _manager;
    private readonly string _tempDir;

    public ProcessManagerTests()
    {
        _repository = Substitute.For<IProcessRepository>();
        _channel = Channel.CreateUnbounded<ProcessWorkItem>();
        _concurrencyState = new ProcessConcurrencyState();

        _manager = new ProcessManager(
            _repository,
            _channel.Writer,
            _concurrencyState,
            Substitute.For<ILogger<ProcessManager>>());

        _tempDir = Path.Combine(Path.GetTempPath(), $"pluralit_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
        File.WriteAllText(Path.Combine(_tempDir, "test.txt"), "hello world");
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }

    [Fact]
    public async Task StartAsync_ValidFolder_CreatesProcessAndEnqueuesWork()
    {
        var entity = new ProcessEntity
        {
            Id = Guid.NewGuid(),
            Status = ProcessStatus.Pending,
            FolderPath = _tempDir,
            StartedAt = DateTime.UtcNow
        };
        _repository.CreateAsync(_tempDir, 5).Returns(entity);

        var result = await _manager.StartAsync(new StartProcessRequest(_tempDir));

        result.Status.Should().Be("RUNNING");
        result.Progress.TotalFiles.Should().Be(1);

        var workItem = await _channel.Reader.ReadAsync();
        workItem.ProcessId.Should().Be(entity.Id);
    }

    [Fact]
    public async Task StartAsync_InvalidFolder_ThrowsArgumentException()
    {
        var act = () => _manager.StartAsync(new StartProcessRequest("/nonexistent/path"));

        await act.Should().ThrowAsync<ArgumentException>()
            .WithMessage("*Folder not found*");
    }

    [Fact]
    public async Task StartAsync_EmptyFolder_ThrowsArgumentException()
    {
        var emptyDir = Path.Combine(Path.GetTempPath(), $"pluralit_empty_{Guid.NewGuid():N}");
        Directory.CreateDirectory(emptyDir);

        try
        {
            var act = () => _manager.StartAsync(new StartProcessRequest(emptyDir));
            await act.Should().ThrowAsync<ArgumentException>()
                .WithMessage("*No .txt files found*");
        }
        finally
        {
            Directory.Delete(emptyDir);
        }
    }

    [Fact]
    public async Task StopAsync_RunningProcess_TransitionsToStopped()
    {
        var processId = Guid.NewGuid();
        var entity = new ProcessEntity
        {
            Id = processId,
            Status = ProcessStatus.Running,
            FolderPath = _tempDir,
            StartedAt = DateTime.UtcNow
        };
        _repository.GetByIdAsync(processId).Returns(entity);
        _concurrencyState.RegisterProcess(processId);

        var result = await _manager.StopAsync(processId);

        result.Status.Should().Be("STOPPED");
    }

    [Fact]
    public async Task StopAsync_CompletedProcess_ThrowsInvalidOperation()
    {
        var processId = Guid.NewGuid();
        var entity = new ProcessEntity
        {
            Id = processId,
            Status = ProcessStatus.Completed,
            FolderPath = _tempDir,
            StartedAt = DateTime.UtcNow
        };
        _repository.GetByIdAsync(processId).Returns(entity);

        var act = () => _manager.StopAsync(processId);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*Invalid state transition*");
    }

    [Fact]
    public async Task StopAsync_NonExistentProcess_ThrowsKeyNotFound()
    {
        _repository.GetByIdAsync(Arg.Any<Guid>()).Returns((ProcessEntity?)null);

        var act = () => _manager.StopAsync(Guid.NewGuid());

        await act.Should().ThrowAsync<KeyNotFoundException>();
    }

    [Fact]
    public async Task PauseAsync_RunningProcess_TransitionsToPaused()
    {
        var processId = Guid.NewGuid();
        var entity = new ProcessEntity
        {
            Id = processId,
            Status = ProcessStatus.Running,
            FolderPath = _tempDir,
            StartedAt = DateTime.UtcNow
        };
        _repository.GetByIdAsync(processId).Returns(entity);
        _concurrencyState.RegisterProcess(processId);

        var result = await _manager.PauseAsync(processId);

        result.Status.Should().Be("PAUSED");
    }

    [Fact]
    public async Task ResumeAsync_PausedProcess_TransitionsToRunning()
    {
        var processId = Guid.NewGuid();
        var entity = new ProcessEntity
        {
            Id = processId,
            Status = ProcessStatus.Paused,
            FolderPath = _tempDir,
            StartedAt = DateTime.UtcNow
        };
        _repository.GetByIdAsync(processId).Returns(entity);
        _concurrencyState.RegisterProcess(processId);

        var result = await _manager.ResumeAsync(processId);

        result.Status.Should().Be("RUNNING");
    }

    [Fact]
    public async Task ResumeAsync_NonPausedProcess_ThrowsInvalidOperation()
    {
        var processId = Guid.NewGuid();
        var entity = new ProcessEntity
        {
            Id = processId,
            Status = ProcessStatus.Running,
            FolderPath = _tempDir,
            StartedAt = DateTime.UtcNow
        };
        _repository.GetByIdAsync(processId).Returns(entity);

        var act = () => _manager.ResumeAsync(processId);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*Only Paused processes can be resumed*");
    }

    [Fact]
    public async Task GetResultsAsync_NonCompletedProcess_ThrowsInvalidOperation()
    {
        var processId = Guid.NewGuid();
        var entity = new ProcessEntity
        {
            Id = processId,
            Status = ProcessStatus.Running,
            FolderPath = _tempDir,
            StartedAt = DateTime.UtcNow
        };
        _repository.GetByIdAsync(processId).Returns(entity);

        var act = () => _manager.GetResultsAsync(processId);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*Results not available*");
    }

    [Fact]
    public async Task GetStatusAsync_ReturnsProcessStatus()
    {
        var processId = Guid.NewGuid();
        var entity = new ProcessEntity
        {
            Id = processId,
            Status = ProcessStatus.Running,
            FolderPath = _tempDir,
            StartedAt = DateTime.UtcNow,
            TotalFiles = 5,
            ProcessedFiles = 2
        };
        _repository.GetByIdAsync(processId).Returns(entity);

        var result = await _manager.GetStatusAsync(processId);

        result.ProcessId.Should().Be(processId);
        result.Progress.TotalFiles.Should().Be(5);
        result.Progress.ProcessedFiles.Should().Be(2);
        result.Progress.Percentage.Should().Be(40);
    }

    [Fact]
    public async Task ListAllAsync_ReturnsAllProcesses()
    {
        _repository.GetAllAsync().Returns(new List<ProcessEntity>
        {
            new() { Id = Guid.NewGuid(), Status = ProcessStatus.Running, StartedAt = DateTime.UtcNow },
            new() { Id = Guid.NewGuid(), Status = ProcessStatus.Completed, StartedAt = DateTime.UtcNow }
        });

        var result = await _manager.ListAllAsync();

        result.Should().HaveCount(2);
    }
}
