namespace Pluralit.Api.Services;

public record FileAnalysisResult(
    string FileName,
    int WordCount,
    int LineCount,
    int CharCount,
    Dictionary<string, int> WordFrequencies);
