using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Xunit;

namespace SmartPantry.Productos;

public class ProductoAppService_Catalogo_Tests
    : SmartPantryApplicationTestBase<SmartPantryApplicationTestModule>
{
    // Mock del catálogo externo: la suite nunca llama a internet.
    private readonly IExternalProductCatalogClient _catalogo =
        Substitute.For<IExternalProductCatalogClient>();

    private IProductoAppService Servicio => GetRequiredService<IProductoAppService>();

    protected override void AfterAddApplication(IServiceCollection services)
    {
        services.AddSingleton(_catalogo);
    }

    [Fact]
    public async Task Buscar_con_texto_demasiado_corto_lanza_error_y_no_llama_al_catalogo()
    {
        await Should.ThrowAsync<Exception>(() =>
            Servicio.SearchExternalAsync(new SearchExternalProductsInput
            {
                Query = "a",
                Page = 1,
                PageSize = 10
            }));

        await _catalogo.DidNotReceiveWithAnyArgs()
            .SearchAsync(default!, default, default, default);
    }

    [Fact]
    public async Task Buscar_devuelve_los_productos_del_catalogo_sin_marcarlos_como_guardados()
    {
        var externo = new ExternalProductDto { Code = "7790000000001", Name = "Fideos" };
        _catalogo
            .SearchAsync(Arg.Any<string>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(new PagedResultDto<ExternalProductDto>(1, new List<ExternalProductDto> { externo }));

        var resultado = await Servicio.SearchExternalAsync(new SearchExternalProductsInput
        {
            Query = "fideos",
            Page = 1,
            PageSize = 10
        });

        resultado.TotalCount.ShouldBe(1);
        resultado.Items[0].Name.ShouldBe("Fideos");
        resultado.Items[0].IsAlreadySaved.ShouldBeFalse();
    }

    [Fact]
    public async Task Buscar_cuando_el_catalogo_responde_429_lanza_error_amigable()
    {
        _catalogo
            .SearchAsync(Arg.Any<string>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns<Task<PagedResultDto<ExternalProductDto>>>(_ =>
                throw new HttpRequestException("limite", null, HttpStatusCode.TooManyRequests));

        await Should.ThrowAsync<UserFriendlyException>(() =>
            Servicio.SearchExternalAsync(new SearchExternalProductsInput
            {
                Query = "fideos",
                Page = 1,
                PageSize = 10
            }));
    }

    [Fact]
    public async Task Guardar_dos_veces_el_mismo_codigo_no_duplica_el_producto()
    {
        _catalogo.GetByBarcodeAsync("7790000000001")
            .Returns(new ExternalProductDto
            {
                Code = "7790000000001",
                Name = "Fideos",
                IngredientsText = "Harina de trigo y agua"
            });
        var input = new GetExternalProductInput { Barcode = "7790000000001" };

        var primero = await Servicio.SaveExternalAsync(input);
        var segundo = await Servicio.SaveExternalAsync(input);

        primero.YaExistia.ShouldBeFalse();
        segundo.YaExistia.ShouldBeTrue();
        segundo.Producto.Id.ShouldBe(primero.Producto.Id);
        primero.PreferenceDataAvailable.ShouldBeTrue();
        segundo.PreferenceDataAvailable.ShouldBeTrue();
        primero.MatchedPreferences.ShouldBeEmpty();
    }
}
