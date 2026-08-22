using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System.IO;
using System.Windows;

namespace photoboothC;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        DotEnv.Load(Path.Combine(AppContext.BaseDirectory, ".env"));
        var builder = WebApplication.CreateBuilder(args);

        builder.Services.AddControllers();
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

        var webApp = builder.Build();
        webApp.MapControllers();

        var webTask = webApp.RunAsync();

        var app = new App();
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
