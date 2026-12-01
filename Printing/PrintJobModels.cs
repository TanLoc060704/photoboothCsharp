namespace photoboothC;

internal sealed class ApiResponse<T>
{
    public string? Status { get; set; }

    public string? Message { get; set; }

    public T? Data { get; set; }
}

internal sealed class PrintJob
{
    public long Id { get; set; }

    public int SessionId { get; set; }

    public long OrderCode { get; set; }

    public string ImageUrl { get; set; } = string.Empty;

    public int PrintQuantity { get; set; }

    public int AttemptCount { get; set; }
}

internal sealed class PrintedJobState
{
    public HashSet<long> PrintedJobIds { get; set; } = [];

    public HashSet<long> PendingCompletionJobIds { get; set; } = [];
}
