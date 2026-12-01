using System;

namespace SmartPantry.Productos;

public class ExternalCatalogMetricsDto
{
    public DateTime WindowStartUtc { get; set; }
    public DateTime WindowEndUtc { get; set; }
    public long TotalRequests { get; set; }
    public long SuccessfulRequests { get; set; }
    public long FailedRequests { get; set; }
    public long RateLimitedRequests { get; set; }
    public long SearchRequests { get; set; }
    public long BarcodeLookupRequests { get; set; }
    public long ResultsReturned { get; set; }
    public double AverageDurationMilliseconds { get; set; }
}

public enum ExternalCatalogOperation
{
    Search,
    BarcodeLookup
}

public interface IExternalCatalogMetrics
{
    void Record(
        ExternalCatalogOperation operation,
        bool succeeded,
        bool rateLimited,
        long durationMilliseconds,
        int resultsReturned);

    ExternalCatalogMetricsDto GetLastHour();
}
