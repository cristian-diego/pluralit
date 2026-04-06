using System.Text.Json.Serialization;

namespace Pluralit.Api.Models.Dtos;

public record ProcessResponse(
    [property: JsonPropertyName("process_id")] Guid ProcessId,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("progress")] ProgressInfo Progress,
    [property: JsonPropertyName("started_at")] DateTime StartedAt,
    [property: JsonPropertyName("estimated_completion")] DateTime? EstimatedCompletion,
    [property: JsonPropertyName("results")] AnalysisResultsDto? Results);

public record ProgressInfo(
    [property: JsonPropertyName("total_files")] int TotalFiles,
    [property: JsonPropertyName("processed_files")] int ProcessedFiles,
    [property: JsonPropertyName("percentage")] double Percentage);

public record AnalysisResultsDto(
    [property: JsonPropertyName("total_words")] long TotalWords,
    [property: JsonPropertyName("total_lines")] long TotalLines,
    [property: JsonPropertyName("total_characters")] long TotalCharacters,
    [property: JsonPropertyName("most_frequent_words")] List<string> MostFrequentWords,
    [property: JsonPropertyName("files_processed")] List<string> FilesProcessed);
