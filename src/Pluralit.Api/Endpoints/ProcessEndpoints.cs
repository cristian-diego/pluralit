using Pluralit.Api.Models.Dtos;
using Pluralit.Api.Services;

namespace Pluralit.Api.Endpoints;

public static class ProcessEndpoints
{
    public static void MapProcessEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/process")
            .WithTags("Process")
;

        group.MapPost("/start", async (StartProcessRequest request, IProcessManager manager) =>
        {
            var response = await manager.StartAsync(request);
            return Results.Accepted($"/process/status/{response.ProcessId}", response);
        })
        .WithName("StartProcess")
        .WithDescription("Start a new document analysis process")
        .Produces<ProcessResponse>(StatusCodes.Status202Accepted)
        .ProducesValidationProblem();

        group.MapPost("/stop/{processId:guid}", async (Guid processId, IProcessManager manager) =>
        {
            var response = await manager.StopAsync(processId);
            return Results.Ok(response);
        })
        .WithName("StopProcess")
        .WithDescription("Stop a specific process");

        group.MapPost("/pause/{processId:guid}", async (Guid processId, IProcessManager manager) =>
        {
            var response = await manager.PauseAsync(processId);
            return Results.Ok(response);
        })
        .WithName("PauseProcess")
        .WithDescription("Pause a running process");

        group.MapPost("/resume/{processId:guid}", async (Guid processId, IProcessManager manager) =>
        {
            var response = await manager.ResumeAsync(processId);
            return Results.Ok(response);
        })
        .WithName("ResumeProcess")
        .WithDescription("Resume a paused process");

        group.MapGet("/status/{processId:guid}", async (Guid processId, IProcessManager manager) =>
        {
            var response = await manager.GetStatusAsync(processId);
            return Results.Ok(response);
        })
        .WithName("GetProcessStatus")
        .WithDescription("Query the status of a process");

        group.MapGet("/list", async (IProcessManager manager) =>
        {
            var response = await manager.ListAllAsync();
            return Results.Ok(response);
        })
        .WithName("ListProcesses")
        .WithDescription("List all processes and their states");

        group.MapGet("/results/{processId:guid}", async (Guid processId, IProcessManager manager) =>
        {
            var response = await manager.GetResultsAsync(processId);
            return Results.Ok(response);
        })
        .WithName("GetProcessResults")
        .WithDescription("Get analysis results for a completed process");
    }
}
