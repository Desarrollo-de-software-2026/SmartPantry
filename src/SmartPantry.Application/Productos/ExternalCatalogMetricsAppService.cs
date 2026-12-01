using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp.Application.Services;

namespace SmartPantry.Productos;

[Authorize(Roles = "admin")]
public class ExternalCatalogMetricsAppService : ApplicationService
{
    private readonly IExternalCatalogMetrics _metrics;

    public ExternalCatalogMetricsAppService(IExternalCatalogMetrics metrics)
    {
        _metrics = metrics;
    }

    public Task<ExternalCatalogMetricsDto> GetLastHourAsync()
    {
        return Task.FromResult(_metrics.GetLastHour());
    }
}
