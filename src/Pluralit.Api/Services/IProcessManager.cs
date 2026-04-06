using Pluralit.Api.Models.Dtos;

namespace Pluralit.Api.Services;

public interface IProcessManager
{
    Task<ProcessResponse> StartAsync(StartProcessRequest request);
    Task<ProcessResponse> StopAsync(Guid processId);
    Task<ProcessResponse> PauseAsync(Guid processId);
    Task<ProcessResponse> ResumeAsync(Guid processId);
    Task<ProcessResponse> GetStatusAsync(Guid processId);
    Task<List<ProcessResponse>> ListAllAsync();
    Task<ProcessResponse> GetResultsAsync(Guid processId);
}
