using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Drawing;
using System.Drawing.Printing;
using System.IO;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;

namespace photoboothC;

internal sealed class PrintJobWorker : BackgroundService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly HttpClient httpClient;
    private readonly HttpClient imageHttpClient;
    private readonly PrintJobOptions options;
    private readonly PrintedJobStore store;
    private readonly PrintJobFileLogger fileLogger;
    private readonly ILogger<PrintJobWorker> logger;
    private readonly SemaphoreSlim pollGate = new(1, 1);
    private readonly SemaphoreSlim printerGate = new(1, 1);
    private volatile string status = "Đang khởi động…";

    internal string Status => status;

    internal string PrinterName => options.PrinterName;

    internal int PrintRotation { get; private set; }

    internal void SetPrintRotation(int degrees)
    {
        PhotoBoothSettingsStore.SavePrintRotation(PrinterName, degrees);
        PrintRotation = degrees;
    }

    internal Task PrintTestAsync(string imagePath, CancellationToken cancellationToken) =>
        PrintAsync(imagePath, 1, cancellationToken);

    public PrintJobWorker(
        HttpClient httpClient,
        IHttpClientFactory httpClientFactory,
        IOptions<PrintJobOptions> options,
        PrintedJobStore store,
        PrintJobFileLogger fileLogger,
        ILogger<PrintJobWorker> logger)
    {
        this.httpClient = httpClient;
        imageHttpClient = httpClientFactory.CreateClient("PrintJobImages");
        this.options = options.Value;
        PrintRotation = PhotoBoothSettingsStore.LoadPrintRotation(PrinterName);
        this.store = store;
        this.fileLogger = fileLogger;
        this.logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (string.IsNullOrWhiteSpace(options.ApiKey))
        {
            status = "Chưa cấu hình PrintJobs__ApiKey";
            const string message = "PrintJobs:ApiKey is empty; automatic printing is disabled.";
            logger.LogError(message);
            await fileLogger.WriteAsync(null, "CONFIGURATION_ERROR", message);
            return;
        }

        await PollSafelyAsync(stoppingToken);

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(options.PollIntervalSeconds));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await PollSafelyAsync(stoppingToken);
        }
    }

    private async Task PollSafelyAsync(CancellationToken cancellationToken)
    {
        if (!await pollGate.WaitAsync(0, cancellationToken))
        {
            return;
        }

        try
        {
            status = "Đang kiểm tra backend…";
            await RetryPendingCompletionsAsync(cancellationToken);

            while (!cancellationToken.IsCancellationRequested)
            {
                PrintJob? job = await GetNextJobAsync(cancellationToken);
                if (job is null)
                {
                    status = $"Backend OK lúc {DateTime.Now:HH:mm:ss} · Hàng đợi trống";
                    break;
                }

                status = $"Đang xử lý job #{job.Id}";
                await ProcessJobAsync(job, cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            status = $"Kiểm tra hàng đợi lỗi lúc {DateTime.Now:HH:mm:ss} · Xem log in";
            logger.LogError(exception, "Print job polling failed; the next poll will retry.");
            await fileLogger.WriteAsync(null, "POLL_FAILED", exception.Message);
        }
        finally
        {
            pollGate.Release();
        }
    }

    private async Task<PrintJob?> GetNextJobAsync(CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await httpClient.GetAsync("api/v1/device/print-jobs/next", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            string detail = await response.Content.ReadAsStringAsync(cancellationToken);
            throw new HttpRequestException($"GET next returned {(int)response.StatusCode}: {detail}");
        }

        ApiResponse<PrintJob>? result = await response.Content.ReadFromJsonAsync<ApiResponse<PrintJob>>(JsonOptions, cancellationToken);
        if (result is null || string.IsNullOrWhiteSpace(result.Status))
        {
            throw new HttpRequestException("GET next returned a response without an application status.");
        }

        // Some backend versions return application errors inside HTTP 200.
        if (!string.Equals(result.Status, "OK", StringComparison.OrdinalIgnoreCase)
            && result.Status != "200"
            && !string.Equals(result.Status, "200 OK", StringComparison.OrdinalIgnoreCase))
        {
            throw new HttpRequestException("GET next returned an error in the response status despite HTTP success.");
        }

        return result.Data;
    }

    private async Task ProcessJobAsync(PrintJob job, CancellationToken cancellationToken)
    {
        string? temporaryPath = null;
        try
        {
            if (await store.WasPrintedAsync(job.Id, cancellationToken))
            {
                await fileLogger.WriteAsync(job.Id, "DUPLICATE_SKIPPED");
                await CompleteAsync(job.Id, cancellationToken);
                return;
            }

            ValidateJob(job);
            ValidatePrinter();
            temporaryPath = await DownloadImageAsync(job, cancellationToken);
            await PrintAsync(temporaryPath, job.PrintQuantity, cancellationToken);

            // Persist before notifying the backend, so a lost complete response cannot print twice.
            await store.MarkPrintedAsync(job.Id, cancellationToken);
            await fileLogger.WriteAsync(job.Id, "PRINTED", $"Copies={job.PrintQuantity}; Printer={options.PrinterName}");
            await CompleteAsync(job.Id, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Print job {JobId} failed.", job.Id);
            await fileLogger.WriteAsync(job.Id, "FAILED", exception.Message);

            if (!await store.WasPrintedAsync(job.Id, CancellationToken.None))
            {
                await FailAsync(job.Id, exception.Message, CancellationToken.None);
            }
        }
        finally
        {
            if (temporaryPath is not null)
            {
                try { File.Delete(temporaryPath); }
                catch (Exception exception) { await fileLogger.WriteAsync(job.Id, "TEMP_DELETE_FAILED", exception.Message); }
            }
        }
    }

    private static void ValidateJob(PrintJob job)
    {
        if (job.PrintQuantity is < 1 or > short.MaxValue)
            throw new InvalidOperationException($"Invalid print quantity: {job.PrintQuantity}.");
        if (string.IsNullOrWhiteSpace(job.ImageUrl))
            throw new InvalidOperationException("The print job has no image URL.");
    }

    private void ValidatePrinter()
    {
        var settings = new PrinterSettings { PrinterName = options.PrinterName };
        if (!settings.IsValid)
            throw new InvalidOperationException($"Printer '{options.PrinterName}' is not installed or unavailable.");
    }

    private async Task<string> DownloadImageAsync(PrintJob job, CancellationToken cancellationToken)
    {
        string path = Path.Combine(Path.GetTempPath(), $"photobooth-print-{job.Id}-{Guid.NewGuid():N}.img");
        try
        {
            using HttpResponseMessage response = await imageHttpClient.GetAsync(job.ImageUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            response.EnsureSuccessStatusCode();
            await using Stream source = await response.Content.ReadAsStreamAsync(cancellationToken);
            await using FileStream destination = File.Create(path);
            await source.CopyToAsync(destination, cancellationToken);
            return path;
        }
        catch
        {
            try { File.Delete(path); } catch { }
            throw;
        }
    }

    private async Task PrintAsync(string imagePath, int copies, CancellationToken cancellationToken)
    {
        await printerGate.WaitAsync(cancellationToken);
        try
        {
        await Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            ValidatePrinter();
            using Image image = Image.FromFile(imagePath);
            RotateFlipType rotation = PrintRotation switch
            {
                90 => RotateFlipType.Rotate90FlipNone,
                180 => RotateFlipType.Rotate180FlipNone,
                270 => RotateFlipType.Rotate270FlipNone,
                _ => RotateFlipType.RotateNoneFlipNone
            };
            if (rotation != RotateFlipType.RotateNoneFlipNone)
                image.RotateFlip(rotation);
            using var document = new PrintDocument
            {
                PrinterSettings = new PrinterSettings
                {
                    PrinterName = options.PrinterName,
                    Copies = (short)copies
                },
                PrintController = new StandardPrintController(),
                OriginAtMargins = false
            };
            document.DefaultPageSettings.Margins = new Margins(0, 0, 0, 0);
            document.PrintPage += (_, eventArgs) =>
            {
                RectangleF bounds = eventArgs.PageBounds;
                if (rotation != RotateFlipType.RotateNoneFlipNone)
                {
                    float scale = Math.Min(bounds.Width / image.Width, bounds.Height / image.Height);
                    float width = image.Width * scale;
                    float height = image.Height * scale;
                    bounds = new RectangleF(
                        bounds.X + (bounds.Width - width) / 2,
                        bounds.Y + (bounds.Height - height) / 2,
                        width, height);
                }
                eventArgs.Graphics!.DrawImage(image, bounds);
                eventArgs.HasMorePages = false;
            };
            document.Print();
        }, cancellationToken);
        }
        finally
        {
            printerGate.Release();
        }
    }

    private async Task CompleteAsync(long jobId, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await httpClient.PostAsJsonAsync(
            $"api/v1/device/print-jobs/{jobId}/complete",
            new { printerName = options.PrinterName },
            cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            string detail = await response.Content.ReadAsStringAsync(cancellationToken);
            throw new HttpRequestException($"Complete returned {(int)response.StatusCode}: {detail}");
        }

        await store.MarkCompletedAsync(jobId, cancellationToken);
        await fileLogger.WriteAsync(jobId, "COMPLETED");
    }

    private async Task FailAsync(long jobId, string message, CancellationToken cancellationToken)
    {
        try
        {
            using HttpResponseMessage response = await httpClient.PostAsJsonAsync(
                $"api/v1/device/print-jobs/{jobId}/fail",
                new { errorMessage = Truncate(message, 1000) },
                cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                string detail = await response.Content.ReadAsStringAsync(cancellationToken);
                await fileLogger.WriteAsync(jobId, "FAIL_REPORT_FAILED", $"HTTP {(int)response.StatusCode}: {detail}");
            }
        }
        catch (Exception exception)
        {
            await fileLogger.WriteAsync(jobId, "FAIL_REPORT_FAILED", exception.Message);
        }
    }

    private async Task RetryPendingCompletionsAsync(CancellationToken cancellationToken)
    {
        foreach (long jobId in await store.GetPendingCompletionsAsync(cancellationToken))
        {
            try
            {
                await CompleteAsync(jobId, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                await fileLogger.WriteAsync(jobId, "COMPLETE_RETRY_FAILED", exception.Message);
            }
        }
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];
}
