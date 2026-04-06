using FluentAssertions;
using Pluralit.Api.Services;

namespace Pluralit.UnitTests;

public class DocumentAnalyzerTests : IDisposable
{
    private readonly string _tempDir;
    private readonly DocumentAnalyzer _analyzer;

    public DocumentAnalyzerTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"pluralit_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
        _analyzer = new DocumentAnalyzer();
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }

    private string CreateTestFile(string content, string fileName = "test.txt")
    {
        var path = Path.Combine(_tempDir, fileName);
        File.WriteAllText(path, content);
        return path;
    }

    [Fact]
    public async Task AnalyzeFileAsync_SingleLine_ReturnsCorrectWordCount()
    {
        var path = CreateTestFile("hello world foo bar");

        var result = await _analyzer.AnalyzeFileAsync(path);

        result.WordCount.Should().Be(4);
    }

    [Fact]
    public async Task AnalyzeFileAsync_MultipleLines_ReturnsCorrectLineCount()
    {
        var path = CreateTestFile("line one\nline two\nline three");

        var result = await _analyzer.AnalyzeFileAsync(path);

        result.LineCount.Should().Be(3);
    }

    [Fact]
    public async Task AnalyzeFileAsync_ReturnsCorrectCharCount()
    {
        var content = "hello world";
        var path = CreateTestFile(content);

        var result = await _analyzer.AnalyzeFileAsync(path);

        result.CharCount.Should().Be(content.Length);
    }

    [Fact]
    public async Task AnalyzeFileAsync_IdentifiesMostFrequentWords()
    {
        var path = CreateTestFile("the the the cat cat dog");

        var result = await _analyzer.AnalyzeFileAsync(path);

        result.WordFrequencies["the"].Should().Be(3);
        result.WordFrequencies["cat"].Should().Be(2);
        result.WordFrequencies["dog"].Should().Be(1);
    }

    [Fact]
    public async Task AnalyzeFileAsync_IsCaseInsensitive()
    {
        var path = CreateTestFile("Hello hello HELLO");

        var result = await _analyzer.AnalyzeFileAsync(path);

        result.WordFrequencies["hello"].Should().Be(3);
    }

    [Fact]
    public async Task AnalyzeFileAsync_IgnoresPunctuation()
    {
        var path = CreateTestFile("hello, world! foo-bar.");

        var result = await _analyzer.AnalyzeFileAsync(path);

        result.WordFrequencies.Should().ContainKey("hello");
        result.WordFrequencies.Should().ContainKey("world");
    }

    [Fact]
    public async Task AnalyzeFileAsync_EmptyFile_ReturnsZeroCounts()
    {
        var path = CreateTestFile("");

        var result = await _analyzer.AnalyzeFileAsync(path);

        result.WordCount.Should().Be(0);
        result.LineCount.Should().Be(0);
        result.CharCount.Should().Be(0);
        result.WordFrequencies.Should().BeEmpty();
    }

    [Fact]
    public async Task AnalyzeFileAsync_ReturnsCorrectFileName()
    {
        var path = CreateTestFile("content", "myfile.txt");

        var result = await _analyzer.AnalyzeFileAsync(path);

        result.FileName.Should().Be("myfile.txt");
    }

    [Fact]
    public async Task AnalyzeFileAsync_CancellationToken_ThrowsWhenCancelled()
    {
        var path = CreateTestFile("some content here for testing cancellation");
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var act = () => _analyzer.AnalyzeFileAsync(path, cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task AnalyzeFileAsync_Utf8Content_HandlesCorrectly()
    {
        var path = CreateTestFile("café résumé naïve");

        var result = await _analyzer.AnalyzeFileAsync(path);

        result.WordCount.Should().Be(3);
    }
}
