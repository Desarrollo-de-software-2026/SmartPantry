using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace SmartPantry.Administracion;

public class AdministracionAppService_Tests
    : SmartPantryApplicationTestBase<SmartPantryApplicationTestModule>
{
    [Fact]
    public async Task GetMetricasAsync_returns_counts_and_external_catalog_snapshot()
    {
        var service = ServiceProvider.GetRequiredService<IAdministracionAppService>();

        var result = await service.GetMetricasAsync();

        result.UsuariosTotales.ShouldBe(result.UsuariosActivos + result.UsuariosDeshabilitados);
        result.ItemsDespensa.ShouldBeGreaterThanOrEqualTo(0);
        result.AlertasActivas.ShouldBeGreaterThanOrEqualTo(0);
        result.IntegracionExterna.ShouldNotBeNull();
        result.IntegracionExterna.Requests.ShouldBe(0);
    }
}
