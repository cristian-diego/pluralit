using System.ComponentModel.DataAnnotations;

namespace Pluralit.Api.Models.Dtos;

public record StartProcessRequest(
    [Required] string FolderPath,
    int BatchSize = 5);
