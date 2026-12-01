using System.Text.Json;
using System.IO;

namespace photoboothC;

internal sealed class PrintedJobStore
{
    private readonly SemaphoreSlim sync = new(1, 1);
    private readonly string path = Path.Combine(AppContext.BaseDirectory, "printed_jobs.json");
    private PrintedJobState? state;

    public async Task<bool> WasPrintedAsync(long jobId, CancellationToken cancellationToken)
    {
        await sync.WaitAsync(cancellationToken);
        try
        {
            await EnsureLoadedAsync(cancellationToken);
            return state!.PrintedJobIds.Contains(jobId);
        }
        finally
        {
            sync.Release();
        }
    }

    public async Task MarkPrintedAsync(long jobId, CancellationToken cancellationToken)
    {
        await sync.WaitAsync(cancellationToken);
        try
        {
            await EnsureLoadedAsync(cancellationToken);
            state!.PrintedJobIds.Add(jobId);
            state.PendingCompletionJobIds.Add(jobId);
            await SaveAsync(cancellationToken);
        }
        finally
        {
            sync.Release();
        }
    }

    public async Task MarkCompletedAsync(long jobId, CancellationToken cancellationToken)
    {
        await sync.WaitAsync(cancellationToken);
        try
        {
            await EnsureLoadedAsync(cancellationToken);
            if (state!.PendingCompletionJobIds.Remove(jobId))
            {
                await SaveAsync(cancellationToken);
            }
        }
        finally
        {
            sync.Release();
        }
    }

    public async Task<long[]> GetPendingCompletionsAsync(CancellationToken cancellationToken)
    {
        await sync.WaitAsync(cancellationToken);
        try
        {
            await EnsureLoadedAsync(cancellationToken);
            return [.. state!.PendingCompletionJobIds];
        }
        finally
        {
            sync.Release();
        }
    }

    private async Task EnsureLoadedAsync(CancellationToken cancellationToken)
    {
        if (state is not null)
        {
            return;
        }

        if (!File.Exists(path))
        {
            state = new PrintedJobState();
            return;
        }

        await using FileStream stream = File.OpenRead(path);
        state = await JsonSerializer.DeserializeAsync<PrintedJobState>(stream, cancellationToken: cancellationToken)
            ?? new PrintedJobState();
    }

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        string temporaryPath = path + ".tmp";
        await using (FileStream stream = File.Create(temporaryPath))
        {
            await JsonSerializer.SerializeAsync(stream, state, cancellationToken: cancellationToken);
        }

        File.Move(temporaryPath, path, true);
    }
}
