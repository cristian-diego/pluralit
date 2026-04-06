using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pluralit.Api.Data;
using Pluralit.Api.Models.Dtos;
using Pluralit.StressTests.Helpers;

namespace Pluralit.StressTests;

public class ConcurrentProcessTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _dbPath;
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public ConcurrentProcessTests()
    {
        _tempDir = TestFileGenerator.CreateTempDirectory();
        _dbPath = Path.Combine(Path.GetTempPath(), $"pluralit_stress_{Guid.NewGuid():N}.db");

        // Create 10 small test files
        for (var i = 0; i < 10; i++)
        {
            var words = string.Join(" ", Enumerable.Range(0, 200).Select(n => $"word{n}"));
            File.WriteAllText(Path.Combine(_tempDir, $"file{i}.txt"), words);
        }

        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.ConfigureServices(services =>
                {
                    var descriptor = services.SingleOrDefault(
                        d => d.ServiceType == typeof(DbContextOptions<AppDbContext>));
                    if (descriptor is not null)
                        services.Remove(descriptor);

                    // File-based SQLite with WAL mode for concurrency
                    services.AddDbContext<AppDbContext>(options =>
                        options.UseSqlite($"Data Source={_dbPath};Cache=Shared"));
                });
            });

        // Ensure DB is created
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Database.EnsureCreated();
        db.Database.ExecuteSqlRaw("PRAGMA journal_mode=WAL;");

        _client = _factory.CreateClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
        if (File.Exists(_dbPath))
            File.Delete(_dbPath);
        if (File.Exists(_dbPath + "-wal"))
            File.Delete(_dbPath + "-wal");
        if (File.Exists(_dbPath + "-shm"))
            File.Delete(_dbPath + "-shm");
    }

    [Fact]
    public async Task StartMultipleProcesses_AllCompleteSuccessfully()
    {
        const int processCount = 10;
        var sw = Stopwatch.StartNew();

        // Start processes sequentially to avoid overwhelming SQLite
        var processIds = new List<Guid>();
        for (var i = 0; i < processCount; i++)
        {
            var response = await _client.PostAsJsonAsync("/process/start",
                new StartProcessRequest(_tempDir));
            response.StatusCode.Should().Be(HttpStatusCode.Accepted,
                $"process {i} should start successfully");

            var body = await response.Content.ReadFromJsonAsync<ProcessResponse>();
            processIds.Add(body!.ProcessId);
        }

        // Wait for all to complete (max 60 seconds)
        var allCompleted = false;
        for (var i = 0; i < 120; i++)
        {
            await Task.Delay(500);
            var listResponse = await _client.GetAsync("/process/list");
            var list = await listResponse.Content.ReadFromJsonAsync<List<ProcessResponse>>();

            var relevant = list!.Where(p => processIds.Contains(p.ProcessId)).ToList();
            if (relevant.All(p => p.Status is "COMPLETED" or "FAILED"))
            {
                allCompleted = true;
                break;
            }
        }

        sw.Stop();
        allCompleted.Should().BeTrue("all processes should complete within timeout");

        // Verify all completed (not failed)
        var finalList = await (await _client.GetAsync("/process/list"))
            .Content.ReadFromJsonAsync<List<ProcessResponse>>();
        var finalRelevant = finalList!.Where(p => processIds.Contains(p.ProcessId)).ToList();

        finalRelevant.Should().AllSatisfy(p =>
            p.Status.Should().Be("COMPLETED"));

        Console.WriteLine($"[STRESS] {processCount} processes completed in {sw.Elapsed.TotalSeconds:F2}s");
    }

    [Fact]
    public async Task RapidStartStop_NoRaceConditions()
    {
        const int iterations = 20;
        var successCount = 0;

        for (var i = 0; i < iterations; i++)
        {
            var startResponse = await _client.PostAsJsonAsync("/process/start",
                new StartProcessRequest(_tempDir));

            if (startResponse.StatusCode != HttpStatusCode.Accepted)
                continue;

            var started = await startResponse.Content.ReadFromJsonAsync<ProcessResponse>();

            // Small delay to let the process register
            await Task.Delay(50);

            // Try to stop
            var stopResponse = await _client.PostAsync(
                $"/process/stop/{started!.ProcessId}", null);

            if (stopResponse.StatusCode is HttpStatusCode.OK or HttpStatusCode.Conflict)
                successCount++;
        }

        successCount.Should().Be(iterations,
            "all start/stop cycles should complete without errors");

        Console.WriteLine($"[STRESS] {iterations} rapid start/stop cycles completed successfully");
    }

    [Fact]
    public async Task HighThroughput_StatusPolling_HandlesLoad()
    {
        // Start a process
        var startResponse = await _client.PostAsJsonAsync("/process/start",
            new StartProcessRequest(_tempDir));
        var started = await startResponse.Content.ReadFromJsonAsync<ProcessResponse>();
        var processId = started!.ProcessId;

        // Wait for it to be queryable
        await Task.Delay(200);

        // Hammer the status endpoint sequentially (SQLite friendly)
        const int requestCount = 50;
        var sw = Stopwatch.StartNew();
        var successCount = 0;

        for (var i = 0; i < requestCount; i++)
        {
            var response = await _client.GetAsync($"/process/status/{processId}");
            if (response.StatusCode == HttpStatusCode.OK)
                successCount++;
        }

        sw.Stop();

        successCount.Should().Be(requestCount);

        var rps = requestCount / sw.Elapsed.TotalSeconds;
        Console.WriteLine($"[STRESS] {requestCount} status requests in {sw.Elapsed.TotalSeconds:F2}s ({rps:F0} req/s)");

        rps.Should().BeGreaterThan(10, "should handle at least 10 requests/second");
    }
}
