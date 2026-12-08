using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using SmartPantry.Preferencias;
using Volo.Abp.SettingManagement;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using SmartPantry.Despensa;
using SmartPantry.Productos;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;
using Volo.Abp.Authorization;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;

namespace SmartPantry.Despensas;

/// <summary>
/// Administra los ítems de la despensa del usuario autenticado.
/// Un ítem que no existe o pertenece a otra persona se responde como 404.
/// </summary>
[Authorize]
public class ItemDespensaAppService : ApplicationService, IItemDespensaAppService
{
    private const int MaxPageSize = 100;

    private readonly IRepository<Despensa, Guid> _despensaRepository;
    private readonly IRepository<ItemDespensa, Guid> _itemRepository;
    private readonly IRepository<Producto, Guid> _productoRepository;
    private readonly IRepository<AdvertenciaVencimiento, Guid> _advertenciaRepository;
    private readonly ISettingManager? _settingManager;
    private readonly IServiceProvider _serviceProvider;

    public ItemDespensaAppService(
        IRepository<Despensa, Guid> despensaRepository,
        IRepository<ItemDespensa, Guid> itemRepository,
        IRepository<Producto, Guid> productoRepository,
        IRepository<AdvertenciaVencimiento, Guid> advertenciaRepository,
        IServiceProvider serviceProvider,
        ISettingManager? settingManager = null)
    {
        _despensaRepository = despensaRepository;
        _itemRepository = itemRepository;
        _productoRepository = productoRepository;
        _advertenciaRepository = advertenciaRepository;
        _settingManager = settingManager;
        _serviceProvider = serviceProvider;
    }

    public async Task<PagedResultDto<ItemDespensaDto>> GetListAsync(PagedAndSortedResultRequestDto input)
    {
        var userId = GetCurrentUserId();
        var ownedPantries = await _despensaRepository.GetListAsync(x => x.IdUsuario == userId);
        var pantryIds = ownedPantries.Select(x => x.Id).ToList();
        if (pantryIds.Count == 0)
        {
            return new PagedResultDto<ItemDespensaDto>(0, new List<ItemDespensaDto>());
        }

        var queryable = await _itemRepository.GetQueryableAsync();
        var query = queryable.Where(x => pantryIds.Contains(x.DespensaId));
        var totalCount = await AsyncExecuter.CountAsync(query);
        var pageSize = Math.Clamp(input.MaxResultCount, 1, MaxPageSize);
        var items = await AsyncExecuter.ToListAsync(
            query
                .OrderBy(x => x.EstaConsumido)
                .ThenBy(x => x.Id)
                .Skip(Math.Max(input.SkipCount, 0))
                .Take(pageSize)
         );

        var productIds = items.Select(x => x.IdProducto).Distinct().ToList();
        var products = productIds.Count == 0
            ? new List<Producto>()
            : await _productoRepository.GetListAsync(x => productIds.Contains(x.Id));
        var productNames = products.ToDictionary(x => x.Id, x => x.Nombre);

        var itemIds = items.Select(x => x.Id).ToList();
        var warnings = itemIds.Count == 0 ? new List<AdvertenciaVencimiento>()
            : await _advertenciaRepository.GetListAsync(x => itemIds.Contains(x.ItemDespensaId) && x.EstaActiva);
        var warningMap = await UserWantsExpiryAlertsAsync()
            ? warnings.ToDictionary(x => x.ItemDespensaId, x => x.TipoAdvertencia)
            : new Dictionary<Guid, string>();
        var diasAviso = await GetExpiryDaysAsync();
        var resultItems = items
            .Select(x => MapItem(
                x,
                productNames.GetValueOrDefault(x.IdProducto),
                warningMap.GetValueOrDefault(x.Id),
                diasAviso))
            .ToList();

        await EnrichPreferenceChecksAsync(userId, products, resultItems);

        return new PagedResultDto<ItemDespensaDto>(totalCount, resultItems);
    }

    private async Task EnrichPreferenceChecksAsync(
        Guid userId,
        List<Producto> products,
        List<ItemDespensaDto> items)
    {
        var catalogClient = _serviceProvider.GetService<IExternalProductCatalogClient>();
        var preferenceMatcher = _serviceProvider.GetService<ExternalProductPreferenceMatcher>();

        if (catalogClient == null || preferenceMatcher == null)
        {
            return;
        }

        var productsById = products.ToDictionary(product => product.Id);

        foreach (var group in items.GroupBy(item => item.IdProducto))
        {
            if (!productsById.TryGetValue(group.Key, out var product) ||
                string.IsNullOrWhiteSpace(product.CodigoBarras))
            {
                // Sin código no se puede consultar el catálogo. Mantener null comunica
                // que no se verificó, sin afirmar que el proveedor carece de datos.
                continue;
            }

            try
            {
                var externalProduct = await catalogClient.GetByBarcodeAsync(product.CodigoBarras);
                if (externalProduct == null)
                {
                    continue;
                }

                await preferenceMatcher.ApplyAsync(userId, externalProduct);

                foreach (var item in group)
                {
                    item.PreferenceDataAvailable = externalProduct.PreferenceDataAvailable;
                    item.MatchedPreferences = externalProduct.MatchedPreferences.ToList();
                }
            }
            catch (HttpRequestException)
            {
                // Dejar la comprobación sin valor evita presentar un fallo de red como ausencia de alérgenos.
            }
            catch (TaskCanceledException)
            {
                // Dejar la comprobación sin valor evita presentar una cancelación como ausencia de alérgenos.
            }
        }
    }

    public async Task<ItemDespensaDto> CreateAsync(CreateItemDespensaDto input)
    {
        var userId = GetCurrentUserId();

        // Solo se puede agregar un producto que ya exista en el catálogo.
        var product = await _productoRepository.FindAsync(input.IdProducto);
        if (product == null)
        {
            throw new EntityNotFoundException(typeof(Producto), input.IdProducto);
        }

        // Busca la despensa del usuario o crea una si todavía no tiene.
        var pantry = await _despensaRepository.FirstOrDefaultAsync(
            x => x.IdUsuario == userId);

        if (pantry == null)
        {
            pantry = new Despensa(GuidGenerator.Create(), userId);
            await _despensaRepository.InsertAsync(pantry, autoSave: true);
        }

        var item = new ItemDespensa(
            GuidGenerator.Create(),
            input.IdProducto,
            input.Cantidad.HasValue
                ? new Cantidad(input.Cantidad.Value, input.Unidad!.Trim())
                : null,
            input.FechaVencimiento.HasValue
                ? new FechaVencimiento(input.FechaVencimiento.Value.Date)
                : null,
            new Nota(input.Nota?.Trim() ?? string.Empty));

        pantry.AgregarItem(item);

        await _itemRepository.InsertAsync(item, autoSave: true);

        var response = MapItem(item, product.Nombre);
        var externalProductCatalogClient = _serviceProvider.GetService<IExternalProductCatalogClient>();
        var preferenceMatcher = _serviceProvider.GetService<ExternalProductPreferenceMatcher>();
        if (!string.IsNullOrWhiteSpace(product.CodigoBarras)
            && externalProductCatalogClient != null
            && preferenceMatcher != null)
        {
            try
            {
                var externalProduct = await externalProductCatalogClient
                    .GetByBarcodeAsync(product.CodigoBarras);
                if (externalProduct != null)
                {
                    await preferenceMatcher.ApplyAsync(userId, externalProduct);
                    response.PreferenceDataAvailable = externalProduct.PreferenceDataAvailable;
                    response.MatchedPreferences = externalProduct.MatchedPreferences;
                }
            }
            catch (HttpRequestException)
            {
                response.PreferenceDataAvailable = false;
                response.MatchedPreferences = new List<string>();
            }
            catch (TaskCanceledException)
            {
                response.PreferenceDataAvailable = false;
                response.MatchedPreferences = new List<string>();
            }
        }

        return response;
    }

    public async Task<ItemDespensaDto> UpdateAsync(Guid id, UpdateItemDespensaDto input)
    {
        var item = await GetOwnedItemAsync(id);
        item.ActualizarCantidad(
            input.Cantidad.HasValue
                ? new Cantidad(input.Cantidad.Value, input.Unidad!.Trim())
                : null);
        item.ActualizarFechaVencimiento(
            input.FechaVencimiento.HasValue
                ? new FechaVencimiento(input.FechaVencimiento.Value.Date)
                : null);

        if (input.Nota != null)
        {
            item.ActualizarNota(input.Nota);
        }

        await _itemRepository.UpdateAsync(item);
        return await MapItemAsync(item);
    }

    public async Task MarkAsConsumedAsync(Guid id)
    {
        var item = await GetOwnedItemAsync(id);
        item.MarcarComoConsumido();
        await _itemRepository.UpdateAsync(item);
    }

    public async Task DeleteAsync(Guid id)
    {
        var item = await GetOwnedItemAsync(id);
        await _advertenciaRepository.DeleteAsync(x => x.ItemDespensaId == item.Id);
        await _itemRepository.DeleteAsync(item);
    }

    private Guid GetCurrentUserId()
    {
        return CurrentUser.Id
            ?? throw new AbpAuthorizationException("Se requiere un usuario autenticado.");
    }

    private async Task<ItemDespensa> GetOwnedItemAsync(Guid id)
    {
        var item = await _itemRepository.FindAsync(id);
        if (item == null)
        {
            throw new EntityNotFoundException(typeof(ItemDespensa), id);
        }

        var userId = GetCurrentUserId();
        var pantry = await _despensaRepository.FirstOrDefaultAsync(
            x => x.Id == item.DespensaId && x.IdUsuario == userId);
        if (pantry == null)
        {
            throw new EntityNotFoundException(typeof(ItemDespensa), id);
        }

        return item;
    }

    private async Task<ItemDespensaDto> MapItemAsync(ItemDespensa item)
    {
        var product = await _productoRepository.FindAsync(item.IdProducto);
        var warning = await UserWantsExpiryAlertsAsync()
            ? await _advertenciaRepository.FirstOrDefaultAsync(x => x.ItemDespensaId == item.Id && x.EstaActiva)
            : null;
        return MapItem(item, product?.Nombre, warning?.TipoAdvertencia, await GetExpiryDaysAsync());
    }

    private async Task<bool> UserWantsExpiryAlertsAsync()
    {
        if (_settingManager == null || !CurrentUser.Id.HasValue) return true;
        var json = await _settingManager.GetOrNullAsync(
            SmartPantry.Settings.SmartPantrySettings.PreferenciasAlimentarias, "U", CurrentUser.Id.Value.ToString(), true);
        if (string.IsNullOrWhiteSpace(json)) return true;
        try { return JsonSerializer.Deserialize<PreferenciasAlimentariasDto>(json)?.AlertasVencimiento ?? true; }
        catch (JsonException) { return true; }
    }

    private async Task<int> GetExpiryDaysAsync()
    {
        if (_settingManager == null || !CurrentUser.Id.HasValue) return 7;
        var json = await _settingManager.GetOrNullAsync(
            SmartPantry.Settings.SmartPantrySettings.PreferenciasAlimentarias, "U", CurrentUser.Id.Value.ToString(), true);
        if (string.IsNullOrWhiteSpace(json)) return 7;
        try { return JsonSerializer.Deserialize<PreferenciasAlimentariasDto>(json)?.DiasAnticipacion ?? 7; }
        catch (JsonException) { return 7; }
    }

    private static ItemDespensaDto MapItem(ItemDespensa item, string? productName, string? warningType = null, int diasAviso = 7)
    {
        var hoy = DateTime.Today;
        var vencimiento = item.FechaVencimiento?.FechaVenc.Date;



        return new ItemDespensaDto
        {
            Id = item.Id,
            IdProducto = item.IdProducto,
            NombreProducto = productName,
            Cantidad = item.Cantidad?.Monto,
            Unidad = item.Cantidad?.Unidad,
            FechaVencimiento = item.FechaVencimiento?.FechaVenc,
            Nota = item.Nota?.Texto,
            EstaVencido = !item.EstaConsumido && vencimiento.HasValue && vencimiento.Value < hoy,
            ProximoAVencer = !item.EstaConsumido && vencimiento.HasValue && vencimiento.Value >= hoy && vencimiento.Value <= hoy.AddDays(diasAviso),
            AdvertenciaVencimiento = warningType,
            EstaConsumido = item.EstaConsumido
        };
    }

}
