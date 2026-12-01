using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace SmartPantry.Productos;

public class Producto : AuditedAggregateRoot<Guid>
{
    public string Nombre { get; private set; }
    public string? Marca { get; private set; }
    public string? Categoria { get; private set; }
    public string? UrlImagen { get; private set; }
    public string? CodigoBarras { get; private set; }

    private Producto()
    {
        // Requerido por EF Core
    }

    public Producto(
        Guid id,
        string nombre,
        string? marca,
        string? categoria,
        string? urlImagen)
        : base(id)
    {
        SetNombre(nombre);
        SetMarca(marca);
        SetCategoria(categoria);

        UrlImagen = NormalizeOptional(urlImagen, nameof(UrlImagen), ProductoConsts.MaxUrlImagenLength);
    }

    public void Actualizar(
        string nombre,
        string? marca,
        string? categoria,
        string? urlImagen)
    {
        SetNombre(nombre);
        SetMarca(marca);
        SetCategoria(categoria);

        UrlImagen = NormalizeOptional(urlImagen, nameof(UrlImagen), ProductoConsts.MaxUrlImagenLength);
    }

    private void SetNombre(string nombre)
    {
        Check.NotNullOrWhiteSpace(
            nombre,
            nameof(nombre),
            ProductoConsts.MaxNombreLength);

        Nombre = nombre.Trim();
    }

    private void SetMarca(string? marca)
    {
        Marca = NormalizeOptional(marca, nameof(Marca), ProductoConsts.MaxMarcaLength);
    }

    private void SetCategoria(string? categoria)
    {
        Categoria = NormalizeOptional(categoria, nameof(Categoria), ProductoConsts.MaxCategoriaLength);
    }

    private static string? NormalizeOptional(string? value, string parameterName, int maxLength)
    {
        var normalized = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        if (normalized?.Length > maxLength)
        {
            throw new ArgumentException($"{parameterName} no puede superar {maxLength} caracteres.", parameterName);
        }

        return normalized;
    }
    public void EstablecerCodigoBarras(string? codigoBarras)
    {
        CodigoBarras = string.IsNullOrWhiteSpace(codigoBarras)
            ? null
            : codigoBarras.Trim();
    }
}
