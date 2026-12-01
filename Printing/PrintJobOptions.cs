namespace photoboothC;

public sealed class PrintJobOptions
{
    public const string SectionName = "PrintJobs";

    public string BaseUrl { get; set; } = "https://pay.bongtx.dev";

    public string ApiKey { get; set; } = string.Empty;

    public string PrinterName { get; set; } = "Canon SELPHY CP1500";

    public int PollIntervalSeconds { get; set; } = 10;
}
