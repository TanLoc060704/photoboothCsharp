namespace photoboothC;

public sealed class EnvSettings
{
    public string StoragePublicUrl { get; set; } = string.Empty;

    public string StorageWebDavBaseUrl { get; set; } = string.Empty;

    public string StorageWebDavUsername { get; set; } = string.Empty;

    public string StorageWebDavPassword { get; set; } = string.Empty;

    public string KestrelHttpUrl { get; set; } = string.Empty;

    public string PrintJobsApiKey { get; set; } = string.Empty;

    public string PrintJobsPrinterName { get; set; } = new PrintJobOptions().PrinterName;
}
