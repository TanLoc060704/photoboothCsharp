using System.Net.Http;
using System.Net.Http.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace photoboothC;

public sealed class PhotoBoothStatusReporter : BackgroundService
{
    private const string ApiKeyHeaderName = "X-API-Key";

    private readonly HttpClient httpClient;
    private readonly PhotoBoothOptions options;
    private readonly ILogger<PhotoBoothStatusReporter> logger;

    public PhotoBoothStatusReporter(
        HttpClient httpClient,
        IOptions<PhotoBoothOptions> options,
        ILogger<PhotoBoothStatusReporter> logger)
    {
        this.httpClient = httpClient;
        this.options = options.Value;
        this.logger = logger;

        httpClient.BaseAddress = new Uri(this.options.BackendBaseUrl, UriKind.Absolute);
        httpClient.Timeout = TimeSpan.FromSeconds(10);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Cho WPF window va camera mot khoang ngan de khoi dong truoc lan cap nhat dau tien.
        await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);

        TimeSpan interval = TimeSpan.FromSeconds(options.StatusUpdateIntervalSeconds);
        using var timer = new PeriodicTimer(interval);

        do
        {
            MainWindow? window = MainWindow.Current;
            bool connected = window?.IsCameraSessionOpen ?? false;
            bool ready = window?.IsPhotoBoothReady ?? false;

            await TrySendStatusAsync(ready, connected, stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        // Dung heartbeat truoc de khong co request READY/BUSY nao ghi de len OFFLINE.
        await base.StopAsync(cancellationToken);

        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(3));
            await TrySendStatusAsync(ready: false, connected: false, timeout.Token);
        }
        catch (OperationCanceledException)
        {
            logger.LogWarning("Timed out while reporting photo booth shutdown.");
        }
    }

    private async Task TrySendStatusAsync(bool ready, bool connected, CancellationToken cancellationToken)
    {
        try
        {
            string relativeUrl = $"api/v1/device/photo-booths/{Uri.EscapeDataString(options.DeviceCode)}/status";
            using var request = new HttpRequestMessage(HttpMethod.Post, relativeUrl);
            request.Headers.Add(ApiKeyHeaderName, options.ApiKey);
            request.Content = JsonContent.Create(new PhotoBoothStatusUpdateRequest(ready, connected));

            using HttpResponseMessage response = await httpClient.SendAsync(request, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                logger.LogInformation(
                    "Reported photo booth {DeviceCode}: ready={Ready}, connected={Connected}.",
                    options.DeviceCode,
                    ready,
                    connected);
                return;
            }

            string responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
            logger.LogWarning(
                "Photo booth status API returned {StatusCode}: {ResponseBody}",
                (int)response.StatusCode,
                responseBody);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Photo booth status request timed out.");
        }
        catch (Exception exception) when (exception is HttpRequestException or InvalidOperationException)
        {
            // Loi backend khong duoc lam dung ung dung camera; lan heartbeat sau se thu lai.
            logger.LogWarning(exception, "Could not report photo booth status.");
        }
    }

    private sealed record PhotoBoothStatusUpdateRequest(bool Ready, bool Connected);
}
