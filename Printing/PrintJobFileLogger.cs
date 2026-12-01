using System.Text;
using System.IO;

namespace photoboothC;

internal sealed class PrintJobFileLogger
{
    private readonly SemaphoreSlim sync = new(1, 1);
    private readonly string logsDirectory = Path.Combine(AppContext.BaseDirectory, "logs");

    public async Task WriteAsync(long? jobId, string result, string? error = null)
    {
        string safeError = string.IsNullOrWhiteSpace(error)
            ? string.Empty
            : $" | Error={error.ReplaceLineEndings(" ")}";
        string line = $"{DateTimeOffset.Now:O} | JobId={jobId?.ToString() ?? "-"} | Result={result}{safeError}{Environment.NewLine}";

        await sync.WaitAsync();
        try
        {
            Directory.CreateDirectory(logsDirectory);
            string path = Path.Combine(logsDirectory, $"print-jobs-{DateTime.Now:yyyyMMdd}.log");
            await File.AppendAllTextAsync(path, line, Encoding.UTF8);
        }
        finally
        {
            sync.Release();
        }
    }
}
