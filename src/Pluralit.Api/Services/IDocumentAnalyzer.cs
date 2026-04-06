namespace Pluralit.Api.Services;

public interface IDocumentAnalyzer
{
    Task<FileAnalysisResult> AnalyzeFileAsync(string filePath, CancellationToken cancellationToken = default);
}
