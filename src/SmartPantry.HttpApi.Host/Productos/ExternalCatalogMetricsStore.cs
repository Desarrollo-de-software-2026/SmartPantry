using System;
using SmartPantry.Productos;

namespace SmartPantry.HttpApi.Host.Clients;

/// <summary>
/// Bounded, process-local metrics. Buckets contain aggregates only; no query,
/// barcode, user, credential, or product response is retained.
/// </summary>
public sealed class ExternalCatalogMetricsStore : IExternalCatalogMetrics
{
    private const int BucketCount = 60;
    private readonly object _gate = new();
    private readonly MinuteBucket?[] _buckets = new MinuteBucket?[BucketCount];

    public void Record(
        ExternalCatalogOperation operation,
        bool succeeded,
        bool rateLimited,
        long durationMilliseconds,
        int resultsReturned)
    {
        var minute = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 60;
        lock (_gate)
        {
            var bucket = GetOrResetBucket(minute);
            bucket.TotalRequests++;
            if (succeeded) bucket.SuccessfulRequests++;
            else bucket.FailedRequests++;
            if (rateLimited) bucket.RateLimitedRequests++;
            bucket.TotalDurationMilliseconds += Math.Max(0, durationMilliseconds);
            bucket.ResultsReturned += Math.Max(0, resultsReturned);

            if (operation == ExternalCatalogOperation.Search) bucket.SearchRequests++;
            else bucket.BarcodeLookupRequests++;
        }
    }

    public ExternalCatalogMetricsDto GetLastHour()
    {
        var now = DateTimeOffset.UtcNow;
        var currentMinute = now.ToUnixTimeSeconds() / 60;
        var firstMinute = currentMinute - (BucketCount - 1);
        long total = 0, successful = 0, failed = 0, limited = 0, results = 0, duration = 0;
        long searches = 0, barcodeLookups = 0;

        lock (_gate)
        {
            foreach (var bucket in _buckets)
            {
                if (bucket is null || bucket.Minute < firstMinute || bucket.Minute > currentMinute) continue;
                total += bucket.TotalRequests;
                successful += bucket.SuccessfulRequests;
                failed += bucket.FailedRequests;
                limited += bucket.RateLimitedRequests;
                results += bucket.ResultsReturned;
                duration += bucket.TotalDurationMilliseconds;
                searches += bucket.SearchRequests;
                barcodeLookups += bucket.BarcodeLookupRequests;
            }
        }

        return new ExternalCatalogMetricsDto
        {
            WindowStartUtc = DateTimeOffset.FromUnixTimeSeconds(firstMinute * 60).UtcDateTime,
            WindowEndUtc = now.UtcDateTime,
            TotalRequests = total,
            SuccessfulRequests = successful,
            FailedRequests = failed,
            RateLimitedRequests = limited,
            SearchRequests = searches,
            BarcodeLookupRequests = barcodeLookups,
            ResultsReturned = results,
            AverageDurationMilliseconds = total == 0 ? 0 : (double)duration / total
        };
    }

    private MinuteBucket GetOrResetBucket(long minute)
    {
        var index = (int)(minute % BucketCount);
        var bucket = _buckets[index];
        if (bucket is null || bucket.Minute != minute)
        {
            bucket = new MinuteBucket { Minute = minute };
            _buckets[index] = bucket;
        }
        return bucket;
    }

    private sealed class MinuteBucket
    {
        public long Minute { get; init; } = -1;
        public long TotalRequests { get; set; }
        public long SuccessfulRequests { get; set; }
        public long FailedRequests { get; set; }
        public long RateLimitedRequests { get; set; }
        public long ResultsReturned { get; set; }
        public long TotalDurationMilliseconds { get; set; }
        public long SearchRequests { get; set; }
        public long BarcodeLookupRequests { get; set; }
    }
}
