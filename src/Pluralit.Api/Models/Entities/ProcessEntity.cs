namespace Pluralit.Api.Models.Entities;

public class ProcessEntity
{
    public Guid Id { get; set; }
    public ProcessStatus Status { get; set; }
    public string FolderPath { get; set; } = string.Empty;
    public int BatchSize { get; set; } = 5;
    public int TotalFiles { get; set; }
    public int ProcessedFiles { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public string? ErrorMessage { get; set; }

    public List<FileResultEntity> FileResults { get; set; } = [];
}
