namespace photoboothC;

public sealed class PhotoBoothOptions
{
    public const string SectionName = "PhotoBooth";

    public string BackendBaseUrl { get; set; } = string.Empty;

    public string DeviceCode { get; set; } = string.Empty;

    public string ApiKey { get; set; } = string.Empty;

    public int StatusUpdateIntervalSeconds { get; set; } = 10;

    // 0 keeps the camera host alive for the whole production shift.
    public int AutoCloseAfterMinutes { get; set; } = 0;

    // 0 keeps Live View running; a positive value sleeps EVF but keeps USB connected.
    public int LiveViewIdleTimeoutMinutes { get; set; } = 4;
}
