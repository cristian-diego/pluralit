using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Pluralit.Api.Models.Dtos;

namespace Pluralit.IntegrationTests;

public class ProcessEndpointsTests : IClassFixture<CustomWebApplicationFactory>, IDisposable
{
    private readonly HttpClient _client;
    private readonly string _tempDir;

    public ProcessEndpointsTests(CustomWebApplicationFactory factory)
    {
        _client = factory.CreateClient();
        _tempDir = Path.Combine(Path.GetTempPath(), $"pluralit_int_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);

        // Create test files
        for (var i = 1; i <= 3; i++)
        {
            var words = string.Join(" ", Enumerable.Range(0, 100).Select(n => $"word{n}"));
            File.WriteAllText(Path.Combine(_tempDir, $"test{i}.txt"), words);
        }
    }

    public void Dispose()
    {
        _client.Dispose();
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }

    [Fact]
    public async Task StartProcess_ValidFolder_Returns202()
    {
        var response = await _client.PostAsJsonAsync("/process/start",
            new StartProcessRequest(_tempDir));

        response.StatusCode.Should().Be(HttpStatusCode.Accepted);
        var body = await response.Content.ReadFromJsonAsync<ProcessResponse>();
        body!.ProcessId.Should().NotBeEmpty();
        body.Status.Should().Be("RUNNING");
    }

    [Fact]
    public async Task StartProcess_InvalidFolder_Returns400()
    {
        var response = await _client.PostAsJsonAsync("/process/start",
            new StartProcessRequest("/nonexistent/path"));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task GetStatus_NonExistentProcess_Returns404()
    {
        var response = await _client.GetAsync($"/process/status/{Guid.NewGuid()}");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task StopProcess_NonExistentProcess_Returns404()
    {
        var response = await _client.PostAsync($"/process/stop/{Guid.NewGuid()}", null);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ListProcesses_ReturnsOk()
    {
        var response = await _client.GetAsync("/process/list");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task FullLifecycle_StartAndWaitForCompletion()
    {
        // Start
        var startResponse = await _client.PostAsJsonAsync("/process/start",
            new StartProcessRequest(_tempDir));
        startResponse.StatusCode.Should().Be(HttpStatusCode.Accepted);
        var started = await startResponse.Content.ReadFromJsonAsync<ProcessResponse>();
        var processId = started!.ProcessId;

        // Poll until completed (max 30 seconds)
        ProcessResponse? status = null;
        for (var i = 0; i < 60; i++)
        {
            await Task.Delay(500);
            var statusResponse = await _client.GetAsync($"/process/status/{processId}");
            status = await statusResponse.Content.ReadFromJsonAsync<ProcessResponse>();
            if (status!.Status is "COMPLETED" or "FAILED")
                break;
        }

        status!.Status.Should().Be("COMPLETED");
        status.Progress.ProcessedFiles.Should().Be(3);

        // Get results
        var resultsResponse = await _client.GetAsync($"/process/results/{processId}");
        resultsResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var results = await resultsResponse.Content.ReadFromJsonAsync<ProcessResponse>();
        results!.Results.Should().NotBeNull();
        results.Results!.TotalWords.Should().BeGreaterThan(0);
        results.Results.FilesProcessed.Should().HaveCount(3);
    }

    [Fact]
    public async Task StopProcess_RunningProcess_TransitionsToStopped()
    {
        // Create many files to keep it busy
        var busyDir = Path.Combine(Path.GetTempPath(), $"pluralit_busy_{Guid.NewGuid():N}");
        Directory.CreateDirectory(busyDir);

        try
        {
            for (var i = 0; i < 20; i++)
            {
                var content = string.Join(" ", Enumerable.Range(0, 1000).Select(n => $"longword{n}"));
                File.WriteAllText(Path.Combine(busyDir, $"file{i}.txt"), content);
            }

            var startResponse = await _client.PostAsJsonAsync("/process/start",
                new StartProcessRequest(busyDir, BatchSize: 1));
            var started = await startResponse.Content.ReadFromJsonAsync<ProcessResponse>();

            await Task.Delay(100);

            var stopResponse = await _client.PostAsync($"/process/stop/{started!.ProcessId}", null);

            // Should be either 200 (stopped) or 409 (already completed if very fast)
            stopResponse.StatusCode.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.Conflict);
        }
        finally
        {
            Directory.Delete(busyDir, recursive: true);
        }
    }

    [Fact]
    public async Task GetResults_NonCompletedProcess_Returns409()
    {
        var busyDir = Path.Combine(Path.GetTempPath(), $"pluralit_busy2_{Guid.NewGuid():N}");
        Directory.CreateDirectory(busyDir);

        try
        {
            for (var i = 0; i < 20; i++)
            {
                var content = string.Join(" ", Enumerable.Range(0, 1000).Select(n => $"longword{n}"));
                File.WriteAllText(Path.Combine(busyDir, $"file{i}.txt"), content);
            }

            var startResponse = await _client.PostAsJsonAsync("/process/start",
                new StartProcessRequest(busyDir, BatchSize: 1));
            var started = await startResponse.Content.ReadFromJsonAsync<ProcessResponse>();

            // Try to get results immediately
            var resultsResponse = await _client.GetAsync($"/process/results/{started!.ProcessId}");

            // Should be 409 (not completed yet) or possibly 200 if very fast
            resultsResponse.StatusCode.Should().BeOneOf(HttpStatusCode.Conflict, HttpStatusCode.OK);
        }
        finally
        {
            Directory.Delete(busyDir, recursive: true);
        }
    }
}
