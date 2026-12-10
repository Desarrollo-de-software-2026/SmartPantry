using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using SmartPantry.Despensa;
using SmartPantry.EntityFrameworkCore;
using SmartPantry.Productos;
using Volo.Abp;
using Volo.Abp.AspNetCore.Mvc;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Autofac;
using Volo.Abp.BackgroundJobs;
using Volo.Abp.BackgroundWorkers;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore.Sqlite;
using Volo.Abp.Modularity;
using Volo.Abp.PermissionManagement;
using Volo.Abp.Security.Claims;
using Volo.Abp.Uow;
using DespensaEntity = SmartPantry.Despensas.Despensa;

namespace SmartPantry.Http;

/// <summary>
/// "Login falso": el rol y el usuario salen de los encabezados del pedido.
/// Sin encabezado de usuario no hay autenticación, así que la API responde 401.
/// </summary>
public class TestAuthHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public const string Scheme = "Test";
    public const string UserIdHeader = "X-Test-UserId";
    public const string RoleHeader = "X-Test-Role";

    public TestAuthHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder) : base(options, logger, encoder)
    {
    }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(UserIdHeader, out var userId))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var claims = new List<Claim>
        {
            new(AbpClaimTypes.UserId, userId.ToString()),
            new(AbpClaimTypes.UserName, "usuario-" + userId)
        };
        if (Request.Headers.TryGetValue(RoleHeader, out var rol))
        {
            claims.Add(new Claim(AbpClaimTypes.Role, rol.ToString()));
        }

        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme));
        return Task.FromResult(
            AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme)));
    }
}

[DependsOn(
    typeof(SmartPantryHttpApiModule),
    typeof(SmartPantryApplicationModule),
    typeof(SmartPantryEntityFrameworkCoreModule),
    typeof(AbpEntityFrameworkCoreSqliteModule),
    typeof(AbpAutofacModule))]
public class SmartPantryHttpApiTestModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        var connection = CrearBaseEnMemoria();
        Configure<AbpDbContextOptions>(options =>
        {
            options.Configure(ctx => ctx.DbContextOptions.UseSqlite(connection));
        });

        Configure<AbpUnitOfWorkDefaultOptions>(options =>
        {
            options.TransactionBehavior = UnitOfWorkTransactionBehavior.Disabled;
        });
        Configure<AbpBackgroundJobOptions>(options => options.IsJobExecutionEnabled = false);
        Configure<AbpBackgroundWorkerOptions>(options => options.IsEnabled = false);

        Configure<AbpAspNetCoreMvcOptions>(options =>
        {
            options.ConventionalControllers.Create(typeof(SmartPantryApplicationModule).Assembly);
        });

        // El catálogo externo siempre es un mock: la suite no usa internet.
        context.Services.AddSingleton(Substitute.For<IExternalProductCatalogClient>());

        context.Services
            .AddAuthentication(options => options.DefaultScheme = TestAuthHandler.Scheme)
            .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.Scheme, _ => { });
    }

    public override void OnApplicationInitialization(ApplicationInitializationContext context)
    {
        var app = context.GetApplicationBuilder();
        app.UseRouting();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseUnitOfWork();
        app.UseConfiguredEndpoints();
    }

    private static SqliteConnection CrearBaseEnMemoria()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var options = new DbContextOptionsBuilder<SmartPantryDbContext>()
            .UseSqlite(connection)
            .Options;
        using var contexto = new SmartPantryDbContext(options);
        contexto.Database.EnsureCreated();
        return connection;
    }
}

/// <summary>Arranca la API una sola vez y la comparten todos los tests.</summary>
public sealed class HttpApiTestHost
{
    private static readonly Lazy<Task<HttpApiTestHost>> InstanciaLazy =
        new(CrearAsync, LazyThreadSafetyMode.ExecutionAndPublication);

    public static Task<HttpApiTestHost> Instance => InstanciaLazy.Value;

    private readonly WebApplication _app;

    private HttpApiTestHost(WebApplication app)
    {
        _app = app;
    }

    private static async Task<HttpApiTestHost> CrearAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Host.UseAutofac();
        await builder.AddApplicationAsync<SmartPantryHttpApiTestModule>();
        var app = builder.Build();
        await app.InitializeApplicationAsync();
        await app.StartAsync();

        var host = new HttpApiTestHost(app);
        await host.OtorgarPermisoAAdminAsync();
        return host;
    }

    /// <summary>Sin userId la llamada va sin token. Con rol "admin" tiene permisos de administrador.</summary>
    public HttpClient CrearCliente(Guid? userId = null, string? rol = null)
    {
        var servidor = (TestServer)_app.Services.GetRequiredService<IServer>();
        var cliente = servidor.CreateClient();
        cliente.DefaultRequestHeaders.Accept.ParseAdd("application/json");
        if (userId.HasValue)
        {
            cliente.DefaultRequestHeaders.Add(TestAuthHandler.UserIdHeader, userId.Value.ToString());
        }
        if (rol != null)
        {
            cliente.DefaultRequestHeaders.Add(TestAuthHandler.RoleHeader, rol);
        }
        return cliente;
    }

    /// <summary>Crea un producto y un ítem de despensa que pertenecen a ese usuario.</summary>
    public async Task<(Guid ProductoId, Guid ItemId)> CrearItemDeUsuarioAsync(Guid userId)
    {
        using var scope = _app.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var uowManager = sp.GetRequiredService<IUnitOfWorkManager>();
        var principal = sp.GetRequiredService<ICurrentPrincipalAccessor>();
        var productos = sp.GetRequiredService<IRepository<Producto, Guid>>();
        var despensas = sp.GetRequiredService<IRepository<DespensaEntity, Guid>>();
        var items = sp.GetRequiredService<IRepository<ItemDespensa, Guid>>();

        using (principal.Change(new Claim(AbpClaimTypes.UserId, userId.ToString())))
        using (var uow = uowManager.Begin(requiresNew: true))
        {
            var producto = new Producto(Guid.NewGuid(), "Fideos", "Marca", "Pastas", null);
            await productos.InsertAsync(producto, autoSave: true);

            var despensa = new DespensaEntity(Guid.NewGuid(), userId);
            await despensas.InsertAsync(despensa, autoSave: true);

            var item = new ItemDespensa(Guid.NewGuid(), producto.Id, null, null, new Nota(string.Empty));
            despensa.AgregarItem(item);
            await items.InsertAsync(item, autoSave: true);

            await uow.CompleteAsync();
            return (producto.Id, item.Id);
        }
    }

    private async Task OtorgarPermisoAAdminAsync()
    {
        using var scope = _app.Services.CreateScope();
        var uowManager = scope.ServiceProvider.GetRequiredService<IUnitOfWorkManager>();
        var seeder = scope.ServiceProvider.GetRequiredService<IPermissionDataSeeder>();

        using var uow = uowManager.Begin(requiresNew: true);
        await seeder.SeedAsync(
            RolePermissionValueProvider.ProviderName,
            "admin",
            new[] { "AbpIdentity.Users" });
        await uow.CompleteAsync();
    }
}