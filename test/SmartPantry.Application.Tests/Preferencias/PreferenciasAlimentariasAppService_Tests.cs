using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Volo.Abp.Validation;
using Xunit;

namespace SmartPantry.Preferencias;

public class PreferenciasAlimentariasAppService_Tests
    : SmartPantryApplicationTestBase<SmartPantryApplicationTestModule>
{
    private IPreferenciasAlimentariasAppService Service =>
        ServiceProvider.GetRequiredService<IPreferenciasAlimentariasAppService>();

    [Fact]
    public async Task UpdateAsync_normalizes_and_deduplicates_watch_terms()
    {
        var input = new PreferenciasAlimentariasDto
        {
            AlertasVencimiento = false,
            DiasAnticipacion = 12,
            Alergenos = new List<string>
            {
                " leche ", "LECHE", "", "   ", new string('x', 51), "gluten"
            }
        };

        var saved = await WithUnitOfWorkAsync(() => Service.UpdateAsync(input));

        saved.AlertasVencimiento.ShouldBeFalse();
        saved.DiasAnticipacion.ShouldBe(12);
        saved.Alergenos.ShouldBe(new[] { "leche", "gluten" });
    }

    [Theory]
    [InlineData(0)]
    [InlineData(31)]
    public async Task UpdateAsync_rejects_days_outside_supported_range(int days)
    {
        await Should.ThrowAsync<AbpValidationException>(() =>
            Service.UpdateAsync(new PreferenciasAlimentariasDto { DiasAnticipacion = days }));
    }
}
