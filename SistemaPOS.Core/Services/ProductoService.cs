using Microsoft.EntityFrameworkCore;
using SistemaPOS.Core.Data;
using SistemaPOS.Core.Helpers;
using SistemaPOS.Core.Models;

namespace SistemaPOS.Core.Services;

public class ProductoService
{
    private readonly AppDbContext _db;

    public ProductoService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<List<Producto>> ObtenerProductosActivosAsync(
        string? filtro = null,
        string? categoria = null,
        string? familia = null)
    {
        var query = _db.Productos
            .AsNoTracking()
            .Where(p => p.Estado);

        if (!string.IsNullOrWhiteSpace(categoria) &&
            !string.Equals(categoria.Trim(), "Todas", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(categoria.Trim(), "General", StringComparison.OrdinalIgnoreCase))
        {
            string catLimpia = categoria.Trim();
            query = query.Where(p => p.Categoria == catLimpia);
        }

        if (!string.IsNullOrWhiteSpace(familia) &&
            !string.Equals(familia.Trim(), "Todas", StringComparison.OrdinalIgnoreCase))
        {
            string famLimpia = familia.Trim();
            query = query.Where(p => p.Familia == famLimpia);
        }

        var lista = await query
            .OrderBy(p => p.Nombre)
            .ToListAsync();

        if (!string.IsNullOrWhiteSpace(filtro))
        {
            lista = lista
                .Where(p => BuscadorHelper.CoincidePorInicioDePalabra(filtro, p.Nombre, p.CodigoBarra))
                .ToList();
        }

        return lista;
    }

    public async Task<List<string>> ObtenerCategoriasAsync()
    {
        return await _db.Productos
            .AsNoTracking()
            .Where(p => p.Estado && !string.IsNullOrWhiteSpace(p.Categoria))
            .Select(p => p.Categoria)
            .Distinct()
            .OrderBy(c => c)
            .ToListAsync();
    }

    public async Task<List<string>> ObtenerFamiliasPorCategoriaAsync(string? categoria = null)
    {
        var query = _db.Productos
            .AsNoTracking()
            .Where(p => p.Estado && !string.IsNullOrWhiteSpace(p.Familia));

        if (!string.IsNullOrWhiteSpace(categoria) &&
            !string.Equals(categoria.Trim(), "Todas", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(categoria.Trim(), "General", StringComparison.OrdinalIgnoreCase))
        {
            string catLimpia = categoria.Trim();
            query = query.Where(p => p.Categoria == catLimpia);
        }

        return await query
            .Select(p => p.Familia)
            .Distinct()
            .OrderBy(f => f)
            .ToListAsync();
    }

    public async Task<Producto> GuardarProductoAsync(Producto producto)
    {
        ArgumentNullException.ThrowIfNull(producto);

        string codigoLimpio = producto.CodigoBarra.Trim();
        string nombreLimpio = producto.Nombre.Trim();
        string categoriaLimpia = string.IsNullOrWhiteSpace(producto.Categoria) ? "General" : producto.Categoria.Trim();
        string familiaLimpia = string.IsNullOrWhiteSpace(producto.Familia) ? "General" : producto.Familia.Trim();

        if (string.IsNullOrWhiteSpace(nombreLimpio))
            throw new ArgumentException("El nombre del producto es obligatorio.", nameof(producto));

        if (string.IsNullOrWhiteSpace(codigoLimpio))
            throw new ArgumentException("El código de barra o SKU es obligatorio.", nameof(producto));

        if (producto.PrecioCosto < 0m)
            throw new ArgumentOutOfRangeException(nameof(producto), "El costo neto no puede ser negativo.");

        if (producto.PrecioVenta < 0m)
            throw new ArgumentOutOfRangeException(nameof(producto), "El precio de venta no puede ser negativo.");

        bool codigoDuplicado = await _db.Productos
            .AsNoTracking()
            .AnyAsync(p => p.Estado &&
                         p.CodigoBarra == codigoLimpio &&
                         p.ProductoID != producto.ProductoID);

        if (codigoDuplicado)
            throw new InvalidOperationException($"Ya existe un producto activo con el código '{codigoLimpio}'.");

        if (producto.ProductoID == 0)
        {
            producto.CodigoBarra = codigoLimpio;
            producto.Nombre = nombreLimpio;
            producto.Categoria = categoriaLimpia;
            producto.Familia = familiaLimpia;
            producto.ImagenArchivo = string.IsNullOrWhiteSpace(producto.ImagenArchivo)
                ? null
                : producto.ImagenArchivo.Trim();
            producto.Estado = true;

            _db.Productos.Add(producto);
            await _db.SaveChangesAsync();
            return producto;
        }

        var existente = await _db.Productos.FindAsync(producto.ProductoID)
            ?? throw new KeyNotFoundException($"No se encontró el producto con ID {producto.ProductoID}.");

        existente.CodigoBarra = codigoLimpio;
        existente.Nombre = nombreLimpio;
        existente.Categoria = categoriaLimpia;
        existente.Familia = familiaLimpia;
        existente.EsPesable = producto.EsPesable;
        existente.PrecioCosto = producto.PrecioCosto;
        existente.PrecioVenta = producto.PrecioVenta;
        existente.Stock = producto.Stock;
        existente.ImagenArchivo = string.IsNullOrWhiteSpace(producto.ImagenArchivo)
            ? null
            : producto.ImagenArchivo.Trim();
        existente.Estado = producto.Estado;

        await _db.SaveChangesAsync();
        return existente;
    }

    public async Task<bool> EliminarProductoAsync(int productoId)
    {
        var producto = await _db.Productos.FindAsync(productoId);
        if (producto is null)
            return false;

        producto.Estado = false;
        await _db.SaveChangesAsync();
        return true;
    }
}