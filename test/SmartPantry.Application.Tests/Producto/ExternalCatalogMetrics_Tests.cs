using System;
using Shouldly;
using Xunit;

namespace SmartPantry.Productos;

public class ExternalCatalogMetrics_Tests
{
    [Fact]
    public void Snapshot_starts_with_zero_counts_and_no_error()
    {
        var metrics = new ExternalCatalogMetrics();

        var result = metrics.Snapshot();

        result.Requests.ShouldBe(0);
        result.Successes.ShouldBe(0);
        result.NotFound.ShouldBe(0);
        result.Errors.ShouldBe(0);
        result.AverageLatencyMilliseconds.ShouldBe(0);
        result.LastErrorCode.ShouldBeNull();
        result.LastErrorAtUtc.ShouldBeNull();
    }

    [Fact]
    public void Snapshot_counts_results_and_calculates_average_latency()
    {
        var metrics = new ExternalCatalogMetrics();
        metrics.RecordSuccess(TimeSpan.FromMilliseconds(100));
        metrics.RecordNotFound(TimeSpan.FromMilliseconds(50));
        metrics.RecordError(TimeSpan.FromMilliseconds(150), "http_503");

        var result = metrics.Snapshot();

        result.Requests.ShouldBe(3);
        result.Successes.ShouldBe(1);
        result.NotFound.ShouldBe(1);
        result.Errors.ShouldBe(1);
        result.AverageLatencyMilliseconds.ShouldBe(100);
        result.LastErrorCode.ShouldBe("http_503");
        result.LastErrorAtUtc.ShouldNotBeNull();
        result.LastErrorAtUtc!.Value.Kind.ShouldBe(DateTimeKind.Utc);
    }

    [Fact]
    public void RecordError_keeps_the_most_recent_error_code()
    {
        var metrics = new ExternalCatalogMetrics();
        metrics.RecordError(TimeSpan.FromMilliseconds(5), "http_500");
        metrics.RecordError(TimeSpan.FromMilliseconds(10), "timeout");

        var result = metrics.Snapshot();

        result.Requests.ShouldBe(2);
        result.Errors.ShouldBe(2);
        result.LastErrorCode.ShouldBe("timeout");
        result.AverageLatencyMilliseconds.ShouldBe(7.5);
    }

    [Fact]
    public void Negative_elapsed_time_does_not_reduce_average_latency()
    {
        var metrics = new ExternalCatalogMetrics();
        metrics.RecordSuccess(TimeSpan.FromMilliseconds(-20));

        metrics.Snapshot().AverageLatencyMilliseconds.ShouldBe(0);
    }
}
