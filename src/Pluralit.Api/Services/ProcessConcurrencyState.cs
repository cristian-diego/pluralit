using System.Collections.Concurrent;

namespace Pluralit.Api.Services;

public class ProcessConcurrencyState
{
    public ConcurrentDictionary<Guid, CancellationTokenSource> CancellationTokens { get; } = new();
    public ConcurrentDictionary<Guid, ManualResetEventSlim> PauseHandles { get; } = new();

    public void RegisterProcess(Guid processId)
    {
        CancellationTokens[processId] = new CancellationTokenSource();
        PauseHandles[processId] = new ManualResetEventSlim(initialState: true); // starts unpaused
    }

    public void CancelProcess(Guid processId)
    {
        if (CancellationTokens.TryGetValue(processId, out var cts))
        {
            cts.Cancel();
        }
        // Also set pause handle so blocked threads can exit
        if (PauseHandles.TryGetValue(processId, out var handle))
        {
            handle.Set();
        }
    }

    public void PauseProcess(Guid processId)
    {
        if (PauseHandles.TryGetValue(processId, out var handle))
        {
            handle.Reset();
        }
    }

    public void ResumeProcess(Guid processId)
    {
        if (PauseHandles.TryGetValue(processId, out var handle))
        {
            handle.Set();
        }
    }

    public void Cleanup(Guid processId)
    {
        if (CancellationTokens.TryRemove(processId, out var cts))
        {
            cts.Dispose();
        }
        if (PauseHandles.TryRemove(processId, out var handle))
        {
            handle.Dispose();
        }
    }
}
