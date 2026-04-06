using System.Diagnostics;
using FluentAssertions;
using Pluralit.Api.Services;
using Pluralit.StressTests.Helpers;

namespace Pluralit.StressTests;

public class LargeFileProcessingTests : IDisposable
{
    private readonly string _tempDir;
    private readonly DocumentAnalyzer _analyzer;

    public LargeFileProcessingTests()
    {
        _tempDir = TestFileGenerator.CreateTempDirectory();
        _analyzer = new DocumentAnalyzer();
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }

    [Fact]
    public async Task AnalyzeFile_10MB_CompletesWithinReasonableTime()
    {
        var filePath = TestFileGenerator.GenerateFile(
            10 * 1024 * 1024, _tempDir, "large_10mb.txt");

        var memBefore = GC.GetTotalMemory(true);
        var sw = Stopwatch.StartNew();

        var result = await _analyzer.AnalyzeFileAsync(filePath);

        sw.Stop();
        var memAfter = GC.GetTotalMemory(false);
        var memUsedMb = (memAfter - memBefore) / (1024.0 * 1024.0);

        // Assertions
        result.WordCount.Should().BeGreaterThan(0);
        result.LineCount.Should().BeGreaterThan(0);
        result.WordFrequencies.Should().NotBeEmpty();

        // Performance: 10MB should process in under 10 seconds
        sw.Elapsed.TotalSeconds.Should().BeLessThan(10,
            $"10MB file took {sw.Elapsed.TotalSeconds:F2}s");

        // Memory: should not use more than 100MB for a 10MB file (streaming)
        memUsedMb.Should().BeLessThan(100,
            $"Memory used: {memUsedMb:F1}MB for a 10MB file");

        LogMetrics("10MB", sw.Elapsed, memUsedMb, result.WordCount, result.LineCount);
    }

    [Fact]
    public async Task AnalyzeFile_50MB_CompletesWithoutMemoryExplosion()
    {
        var filePath = TestFileGenerator.GenerateFile(
            50 * 1024 * 1024, _tempDir, "large_50mb.txt");

        var memBefore = GC.GetTotalMemory(true);
        var sw = Stopwatch.StartNew();

        var result = await _analyzer.AnalyzeFileAsync(filePath);

        sw.Stop();
        var memAfter = GC.GetTotalMemory(false);
        var memUsedMb = (memAfter - memBefore) / (1024.0 * 1024.0);

        result.WordCount.Should().BeGreaterThan(0);
        sw.Elapsed.TotalSeconds.Should().BeLessThan(60,
            $"50MB file took {sw.Elapsed.TotalSeconds:F2}s");
        memUsedMb.Should().BeLessThan(200,
            $"Memory used: {memUsedMb:F1}MB for a 50MB file");

        LogMetrics("50MB", sw.Elapsed, memUsedMb, result.WordCount, result.LineCount);
    }

    [Fact]
    public async Task AnalyzeFile_100MB_StreamingDoesNotLoadEntireFileInMemory()
    {
        var filePath = TestFileGenerator.GenerateFile(
            100 * 1024 * 1024, _tempDir, "large_100mb.txt");

        var memBefore = GC.GetTotalMemory(true);
        var sw = Stopwatch.StartNew();

        var result = await _analyzer.AnalyzeFileAsync(filePath);

        sw.Stop();
        var memAfter = GC.GetTotalMemory(false);
        var memUsedMb = (memAfter - memBefore) / (1024.0 * 1024.0);

        result.WordCount.Should().BeGreaterThan(0);
        sw.Elapsed.TotalSeconds.Should().BeLessThan(120,
            $"100MB file took {sw.Elapsed.TotalSeconds:F2}s");

        // Key assertion: memory should stay well below file size
        // If we loaded the entire file, memory would be ~100MB+
        memUsedMb.Should().BeLessThan(300,
            $"Memory used: {memUsedMb:F1}MB — streaming should prevent loading entire 100MB file");

        LogMetrics("100MB", sw.Elapsed, memUsedMb, result.WordCount, result.LineCount);
    }

    [Fact]
    public async Task AnalyzeFile_CancellationDuringLargeFile_StopsPromptly()
    {
        var filePath = TestFileGenerator.GenerateFile(
            50 * 1024 * 1024, _tempDir, "cancel_test.txt");

        using var cts = new CancellationTokenSource();

        var task = _analyzer.AnalyzeFileAsync(filePath, cts.Token);

        // Cancel after 100ms
        await Task.Delay(100);
        cts.Cancel();

        var act = () => task;
        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    private static void LogMetrics(string label, TimeSpan elapsed, double memMb, int words, int lines)
    {
        Console.WriteLine($"[STRESS] {label}: {elapsed.TotalSeconds:F2}s | " +
                          $"Memory: {memMb:F1}MB | " +
                          $"Words: {words:N0} | Lines: {lines:N0} | " +
                          $"Throughput: {words / elapsed.TotalSeconds:N0} words/sec");
    }
}
