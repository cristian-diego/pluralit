using System.Text.RegularExpressions;

namespace Pluralit.Api.Services;

public partial class DocumentAnalyzer : IDocumentAnalyzer
{
    [GeneratedRegex(@"\b\w+\b", RegexOptions.Compiled)]
    private static partial Regex WordPattern();

    public async Task<FileAnalysisResult> AnalyzeFileAsync(string filePath, CancellationToken cancellationToken = default)
    {
        var wordFrequencies = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var wordCount = 0;
        var lineCount = 0;
        var charCount = 0;

        using var reader = new StreamReader(filePath);
        while (await reader.ReadLineAsync(cancellationToken) is { } line)
        {
            cancellationToken.ThrowIfCancellationRequested();

            lineCount++;
            charCount += line.Length;

            var matches = WordPattern().Matches(line);
            wordCount += matches.Count;

            foreach (Match match in matches)
            {
                var word = match.Value.ToLowerInvariant();
                wordFrequencies[word] = wordFrequencies.GetValueOrDefault(word) + 1;
            }
        }

        return new FileAnalysisResult(
            Path.GetFileName(filePath),
            wordCount,
            lineCount,
            charCount,
            wordFrequencies);
    }
}
