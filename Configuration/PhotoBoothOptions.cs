namespace photoboothC;

public sealed class PhotoBoothOptions
{
    public const string SectionName = "PhotoBooth";

    public string BackendBaseUrl { get; set; } = string.Empty;

    public string DeviceCode { get; set; } = string.Empty;

    public string ApiKey { get; set; } = string.Empty;

    public int StatusUpdateIntervalSeconds { get; set; } = 10;

    public int AutoCloseAfterMinutes { get; set; } = 4;
}
