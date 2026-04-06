namespace Pluralit.Api.Models.Entities;

public class FileResultEntity
{
    public Guid Id { get; set; }
    public Guid ProcessId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public int WordCount { get; set; }
    public int LineCount { get; set; }
    public int CharCount { get; set; }
    public string TopWordsJson { get; set; } = "[]";

    public ProcessEntity Process { get; set; } = null!;
}
