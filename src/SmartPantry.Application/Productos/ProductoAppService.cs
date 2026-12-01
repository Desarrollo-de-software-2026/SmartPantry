using Microsoft.AspNetCore.Authorization;
using System;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;
using Volo.Abp.Domain.Repositories;

namespace SmartPantry.Productos;

[Authorize]
public class ProductoAppService : CrudAppService<
    Producto,
    ProductoDto,
    Guid,
    GetProductosInput,
    CreateProductoDto,
    UpdateProductoDto>,
    IProductoAppService
{
    private readonly IExternalProductCatalogClient? _externalProductCatalogClient;
    private readonly ExternalProductPreferenceMatcher? _preferenceMatcher;

    // 1. Constructor para el CRUD clásico (usado por las pruebas anteriores y el contenedor base)
    public ProductoAppService(IRepository<Producto, Guid> repository) : base(repository)
    {
    }

    // 2. Constructor para cuando se inyecta el cliente externo (usado por el Host y el TP07)
    public ProductoAppService(
        IRepository<Producto, Guid> repository,
        IExternalProductCatalogClient externalProductCatalogClient) : base(repository)
    {
        _externalProductCatalogClient = externalProductCatalogClient;
    }

    public ProductoAppService(
        IRepository<Producto, Guid> repository,
        IExternalProductCatalogClient externalProductCatalogClient,
        ExternalProductPreferenceMatcher preferenceMatcher) : base(repository)
    {
        _externalProductCatalogClient = externalProductCatalogClient;
        _preferenceMatcher = preferenceMatcher;
    }

    // Método del TP07: Consulta externa por código de barras
    [Authorize]
    public async Task<ExternalProductDto?> GetExternalAsync(GetExternalProductInput input)
    {
        if (_externalProductCatalogClient == null)
        {
            throw new InvalidOperationException("El cliente externo no está configurado.");
        }

        var product = await _externalProductCatalogClient.GetByBarcodeAsync(input.Barcode);
        // The external lookup can also be instantiated without an ABP user context
        // (for example, in isolated unit tests). Only resolve CurrentUser when the
        // preference matcher is configured and there is a product to enrich.
        if (product != null && _preferenceMatcher != null && CurrentUser.Id.HasValue)
            await _preferenceMatcher.ApplyAsync(CurrentUser.Id.Value, product);
        return product;
    }
}
