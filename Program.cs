using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Configuration;
using System.IO;
using System.Windows;
using System.Net.Http.Headers;

namespace photoboothC;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        DotEnv.Load(Path.Combine(AppContext.BaseDirectory, ".env"));
        var builder = WebApplication.CreateBuilder(args);
        builder.Configuration.AddJsonFile(
            Path.Combine(AppContext.BaseDirectory, "photobooth.json"),
            optional: false,
            reloadOnChange: true);

        builder.Services.AddControllers();
        builder.Services
            .AddOptions<PhotoBoothOptions>()
            .Bind(builder.Configuration.GetSection(PhotoBoothOptions.SectionName))
            .Validate(options => Uri.TryCreate(options.BackendBaseUrl, UriKind.Absolute, out _),
                "PhotoBooth:BackendBaseUrl must be an absolute URL.")
            .Validate(options => !string.IsNullOrWhiteSpace(options.DeviceCode),
                "PhotoBooth:DeviceCode is required.")
            .Validate(options => !string.IsNullOrWhiteSpace(options.ApiKey),
                "PhotoBooth:ApiKey is required.")
            .Validate(options => options.StatusUpdateIntervalSeconds >= 5,
                "PhotoBooth:StatusUpdateIntervalSeconds must be at least 5.")
            .Validate(options => options.AutoCloseAfterMinutes >= 0,
                "PhotoBooth:AutoCloseAfterMinutes cannot be negative.")
            .Validate(options => options.LiveViewIdleTimeoutMinutes >= 0,
                "PhotoBooth:LiveViewIdleTimeoutMinutes cannot be negative.")
            .ValidateOnStart();
        builder.Services.Configure<StorageOptions>(builder.Configuration.GetSection("Storage"));
        builder.Services.Configure<FormOptions>(options =>
        {
            options.MultipartBodyLengthLimit = 25L * 1024 * 1024;
        });
        builder.WebHost.ConfigureKestrel(options =>
        {
            options.Limits.MaxRequestBodySize = 25L * 1024 * 1024;
        });
        builder.Services.AddHttpClient<PhotoStorageService>();
        builder.Services.AddHttpClient<PhotoBoothStatusReporter>();
        builder.Services.AddHostedService(provider => provider.GetRequiredService<PhotoBoothStatusReporter>());
        builder.Services
            .AddOptions<PrintJobOptions>()
            .Bind(builder.Configuration.GetSection(PrintJobOptions.SectionName))
            .Validate(options => Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out _),
                "PrintJobs:BaseUrl must be an absolute URL.")
            .Validate(options => !string.IsNullOrWhiteSpace(options.PrinterName),
                "PrintJobs:PrinterName is required.")
            .Validate(options => options.PollIntervalSeconds > 0,
                "PrintJobs:PollIntervalSeconds must be greater than zero.")
            .ValidateOnStart();
        builder.Services.AddSingleton<PrintedJobStore>();
        builder.Services.AddSingleton<PrintJobFileLogger>();
        builder.Services.AddHttpClient("PrintJobImages", client =>
        {
            client.Timeout = TimeSpan.FromSeconds(15);
        });
        builder.Services.AddHttpClient(nameof(PrintJobWorker), (provider, client) =>
        {
            PrintJobOptions options = provider.GetRequiredService<Microsoft.Extensions.Options.IOptions<PrintJobOptions>>().Value;
            client.BaseAddress = new Uri(options.BaseUrl.TrimEnd('/') + "/");
            client.Timeout = TimeSpan.FromSeconds(15);
            if (!string.IsNullOrWhiteSpace(options.ApiKey))
            {
                client.DefaultRequestHeaders.Add("X-API-Key", options.ApiKey);
            }
            client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        });
        builder.Services.AddHostedService(provider => provider.GetRequiredService<PrintJobWorker>());
        builder.Services.AddSingleton<PrintJobWorker>(provider =>
            ActivatorUtilities.CreateInstance<PrintJobWorker>(provider,
                provider.GetRequiredService<System.Net.Http.IHttpClientFactory>().CreateClient(nameof(PrintJobWorker))));

        var webApp = builder.Build();
        webApp.MapControllers();

        var webTask = webApp.RunAsync();

        var app = new App { PrintWorker = webApp.Services.GetRequiredService<PrintJobWorker>() };
        app.InitializeComponent();
        app.Exit += async (_, _) =>
        {
            await webApp.StopAsync(TimeSpan.FromSeconds(5));
            await webApp.DisposeAsync();
        };

        app.Run();
        webTask.GetAwaiter().GetResult();
    }
}
