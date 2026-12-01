using System;
using Volo.Abp.Application.Dtos;

namespace SmartPantry.Productos;

public class ProductoDto : AuditedEntityDto<Guid>
{
    public string Nombre { get; set; } = string.Empty;
    public string? Marca { get; set; }
    public string? Categoria { get; set; }
    public string? UrlImagen { get; set; }
    public string? CodigoBarras { get; set; }
}

public class CreateProductoDto
{
    public string Nombre { get; set; } = string.Empty;
    public string? Marca { get; set; }
    public string? Categoria { get; set; }
    public string? UrlImagen { get; set; }
}

public class UpdateProductoDto
{
    public string Nombre { get; set; } = string.Empty;
    public string? Marca { get; set; }
    public string? Categoria { get; set; }
    public string? UrlImagen { get; set; }
}

public class GetProductosInput : PagedAndSortedResultRequestDto
{
    public string Filter { get; set; } = string.Empty;
}
