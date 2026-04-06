namespace Pluralit.Api.Services;

public record ProcessWorkItem(Guid ProcessId, string FolderPath, int BatchSize);
