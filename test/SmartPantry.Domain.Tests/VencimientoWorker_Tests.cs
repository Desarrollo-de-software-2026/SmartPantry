using System;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using SmartPantry.Despensa;
using SmartPantry.Despensas;
using SmartPantry.Productos;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Threading;
using Volo.Abp.Uow;
using Xunit;

namespace SmartPantry;

public class VencimientoWorker_Tests : SmartPantryDomainTestBase<SmartPantryDomainTestModule>
{
    [Fact]
    public async Task Dos_ejecuciones_del_worker_no_duplican_advertencias()
    {
        var userId = Guid.NewGuid();
        var producto = new Producto(Guid.NewGuid(), "Leche", null, null, null);
        var item = new ItemDespensa(
            Guid.NewGuid(),
            producto.Id,
            new Cantidad(1, "unidad"),
            new FechaVencimiento(DateTime.Today.AddDays(3)),
            new Nota(string.Empty));
        var despensa = new SmartPantry.Despensas.Despensa(Guid.NewGuid(), userId);
        despensa.AgregarItem(item);

        using (var setup = await BeginUnitOfWorkAsync())
        {
            await ServiceProvider.GetRequiredService<IRepository<Producto, Guid>>()
                .InsertAsync(producto);
            await ServiceProvider.GetRequiredService<IRepository<SmartPantry.Despensas.Despensa, Guid>>()
                .InsertAsync(despensa);
            await setup.CompleteAsync();
        }

        var worker = new VencimientoWorker(
            ServiceProvider.GetRequiredService<AbpAsyncTimer>(),
            ServiceProvider.GetRequiredService<IServiceScopeFactory>());

        await worker.RunOnceAsync(ServiceProvider);
        await worker.RunOnceAsync(ServiceProvider);

        using var verification = await BeginUnitOfWorkAsync();
        var alerts = await ServiceProvider
            .GetRequiredService<IRepository<AdvertenciaVencimiento, Guid>>()
            .GetListAsync(alert => alert.ItemDespensaId == item.Id);
        alerts.Count.ShouldBe(1);
    }

    private Task<IUnitOfWork> BeginUnitOfWorkAsync()
    {
        var manager = ServiceProvider.GetRequiredService<IUnitOfWorkManager>();
        return Task.FromResult(manager.Begin(new AbpUnitOfWorkOptions()));
    }
}
