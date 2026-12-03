using System;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using Shouldly;
using Xunit;

namespace SmartPantry.Http;

public class SeguridadHttp_Tests
{
    private const string RutaDespensa = "/api/app/item-despensa";
    private const string RutaProductos = "/api/app/producto";
    private const string RutaUsuarios = "/api/identity/users";

    [Theory]
    [InlineData(RutaDespensa)]
    [InlineData(RutaProductos)]
    [InlineData(RutaUsuarios)]
    public async Task Sin_token_la_api_responde_401(string ruta)
    {
        var host = await HttpApiTestHost.Instance;
        using var cliente = host.CrearCliente();

        var respuesta = await cliente.GetAsync(ruta);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Usuario_comun_puede_ver_su_despensa()
    {
        var host = await HttpApiTestHost.Instance;
        using var cliente = host.CrearCliente(Guid.NewGuid());

        var respuesta = await cliente.GetAsync(RutaDespensa);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Usuario_comun_no_puede_listar_usuarios_del_sistema()
    {
        var host = await HttpApiTestHost.Instance;
        using var cliente = host.CrearCliente(Guid.NewGuid());

        var respuesta = await cliente.GetAsync(RutaUsuarios);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Administrador_puede_listar_usuarios_del_sistema()
    {
        var host = await HttpApiTestHost.Instance;
        using var cliente = host.CrearCliente(Guid.NewGuid(), rol: "admin");

        var respuesta = await cliente.GetAsync(RutaUsuarios);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task La_despensa_solo_muestra_los_items_del_propio_usuario()
    {
        var host = await HttpApiTestHost.Instance;
        var duenio = Guid.NewGuid();
        var otro = Guid.NewGuid();
        await host.CrearItemDeUsuarioAsync(duenio);

        using var clienteDuenio = host.CrearCliente(duenio);
        using var clienteOtro = host.CrearCliente(otro);

        (await ContarAsync(clienteDuenio, RutaDespensa)).ShouldBe(1);
        (await ContarAsync(clienteOtro, RutaDespensa)).ShouldBe(0);
    }

    [Fact]
    public async Task Un_usuario_no_puede_borrar_el_item_de_otro()
    {
        var host = await HttpApiTestHost.Instance;
        var duenio = Guid.NewGuid();
        var intruso = Guid.NewGuid();
        var (_, itemId) = await host.CrearItemDeUsuarioAsync(duenio);

        using var clienteIntruso = host.CrearCliente(intruso);
        using var clienteDuenio = host.CrearCliente(duenio);

        var rechazado = await clienteIntruso.DeleteAsync($"{RutaDespensa}/{itemId}");
        rechazado.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        // Control: el dueño sí puede. Así sabemos que el 404 de arriba fue por
        // propiedad y no porque la ruta esté mal.
        var permitido = await clienteDuenio.DeleteAsync($"{RutaDespensa}/{itemId}");
        permitido.IsSuccessStatusCode.ShouldBeTrue();
    }

    [Fact]
    public async Task Un_usuario_no_puede_ver_el_producto_de_otro()
    {
        var host = await HttpApiTestHost.Instance;
        var duenio = Guid.NewGuid();
        var intruso = Guid.NewGuid();
        var (productoId, _) = await host.CrearItemDeUsuarioAsync(duenio);

        using var clienteIntruso = host.CrearCliente(intruso);
        using var clienteDuenio = host.CrearCliente(duenio);

        var rechazado = await clienteIntruso.GetAsync($"{RutaProductos}/{productoId}");
        rechazado.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        var permitido = await clienteDuenio.GetAsync($"{RutaProductos}/{productoId}");
        permitido.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private static async Task<int> ContarAsync(HttpClient cliente, string ruta)
    {
        var respuesta = await cliente.GetAsync(ruta);
        respuesta.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var json = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("totalCount").GetInt32();
    }
}