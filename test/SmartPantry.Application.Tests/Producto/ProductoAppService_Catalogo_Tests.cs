using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Shouldly;
using SmartPantry.Preferencias;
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

    [Fact]
    public async Task Preferencias_persistidas_se_aplican_al_consultar_guardar_y_agregar_a_despensa()
    {
        var preferencias = ServiceProvider.GetRequiredService<IPreferenciasAlimentariasAppService>();
        await WithUnitOfWorkAsync(() => preferencias.UpdateAsync(new PreferenciasAlimentariasDto
        {
            Alergenos = new List<string> { "maní" },
            AlertasVencimiento = true,
            DiasAnticipacion = 7
        }));

        var consultaPorCodigo = new ExternalProductDto
        {
            Code = "7790000000101",
            Name = "Barra de cereal",
            IngredientsText = "Avena y peanut",
            PreferenceDataAvailable = true
        };
        _catalogo.GetByBarcodeAsync(consultaPorCodigo.Code).Returns(_ => Clone(consultaPorCodigo));
        var consultado = await WithUnitOfWorkAsync(() => Servicio.GetExternalAsync(
            new GetExternalProductInput { Barcode = consultaPorCodigo.Code }));
        consultado!.MatchedPreferences.ShouldContain("maní");

        var consultaTexto = new ExternalProductDto
        {
            Code = "7790000000102",
            Name = "Galletitas",
            IngredientsText = "Harina, maní y azúcar",
            AllergenTags = new List<string> { "en:peanuts" }
        };
        _catalogo.SearchAsync(Arg.Any<string>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(_ => new PagedResultDto<ExternalProductDto>(1,
                new List<ExternalProductDto> { Clone(consultaTexto) }));
        var buscados = await WithUnitOfWorkAsync(() => Servicio.SearchExternalAsync(
            new SearchExternalProductsInput { Query = "galletitas", Page = 1, PageSize = 10 }));
        buscados.Items[0].MatchedPreferences.ShouldContain("maní");

        var productoParaGuardar = new ExternalProductDto
        {
            Code = "7790000000103",
            Name = "Chocolate",
            IngredientsText = "Cacao, peanut",
            PreferenceDataAvailable = true
        };
        _catalogo.GetByBarcodeAsync(productoParaGuardar.Code).Returns(_ => Clone(productoParaGuardar));
        var guardado = await WithUnitOfWorkAsync(() => Servicio.SaveExternalAsync(
            new GetExternalProductInput { Barcode = productoParaGuardar.Code }));
        guardado.PreferenceDataAvailable.ShouldBe(true);
        guardado.MatchedPreferences.ShouldContain("maní");

        var pantryService = ServiceProvider.GetRequiredService<SmartPantry.Despensas.ItemDespensaAppService>();
        var agregado = await WithUnitOfWorkAsync(() => pantryService.CreateAsync(new()
        {
            IdProducto = guardado.Producto.Id
        }));
        agregado.PreferenceDataAvailable.ShouldBe(true);
        agregado.MatchedPreferences!.ShouldContain("maní");
        (await WithUnitOfWorkAsync(() => preferencias.GetAsync())).Alergenos.ShouldContain("maní");
    }

    private static ExternalProductDto Clone(ExternalProductDto product) => new()
    {
        Code = product.Code,
        Name = product.Name,
        IngredientsText = product.IngredientsText
    };
}
