using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Pluralit.Api.Models.Dtos;

public record StartProcessRequest(
    [property: JsonPropertyName("folder_path")][Required] string FolderPath,
    [property: JsonPropertyName("batch_size")] int BatchSize = 5);
