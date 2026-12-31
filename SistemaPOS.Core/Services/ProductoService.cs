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
        await AppDbContext.AsegurarEsquemaPreciosAsync(_db);
        var lista = await _db.Productos
            .AsNoTracking()
            .Where(p => p.Estado)
            .OrderBy(p => p.Nombre)
            .ToListAsync();

        string? catLimpia = !string.IsNullOrWhiteSpace(categoria) &&
            !string.Equals(categoria.Trim(), "Todas", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(categoria.Trim(), "General", StringComparison.OrdinalIgnoreCase)
            ? categoria.Trim()
            : null;

        if (catLimpia is not null)
        {
            lista = lista
                .Where(p => p.PerteneceACategoria(catLimpia))
                .ToList();
        }

        if (!string.IsNullOrWhiteSpace(familia) &&
            !string.Equals(familia.Trim(), "Todas", StringComparison.OrdinalIgnoreCase))
        {
            string famLimpia = familia.Trim();
            lista = lista
                .Where(p => string.Equals(p.ObtenerFamiliaEnCategoria(catLimpia)?.Trim(), famLimpia, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        if (!string.IsNullOrWhiteSpace(filtro))
        {
            lista = lista
                .Where(p => BuscadorHelper.CoincidePorInicioDePalabra(filtro, p.Nombre, p.CodigoBarra, p.CodigoInterno, p.NombreCorto))
                .ToList();
        }

        return lista;
    }

    public async Task<List<string>> ObtenerCategoriasAsync()
    {
        var activos = await _db.Productos
            .AsNoTracking()
            .Where(p => p.Estado)
            .ToListAsync();

        return activos
            .SelectMany(p => p.ObtenerCategoriasTodas())
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(c => c)
            .ToList();
    }

    public async Task<List<string>> ObtenerFamiliasPorCategoriaAsync(string? categoria = null)
    {
        var activos = await _db.Productos
            .AsNoTracking()
            .Where(p => p.Estado)
            .ToListAsync();

        string? catLimpia = !string.IsNullOrWhiteSpace(categoria) &&
            !string.Equals(categoria.Trim(), "Todas", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(categoria.Trim(), "General", StringComparison.OrdinalIgnoreCase)
            ? categoria.Trim()
            : null;

        if (catLimpia is not null)
        {
            activos = activos.Where(p => p.PerteneceACategoria(catLimpia)).ToList();
        }

        return activos
            .Select(p => p.ObtenerFamiliaEnCategoria(catLimpia))
            .Where(f => !string.IsNullOrWhiteSpace(f))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(f => f)
            .ToList();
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
            await AppDbContext.AsegurarEsquemaPreciosAsync(_db);
            producto.CodigoBarra = codigoLimpio;
            producto.CodigoInterno = (producto.CodigoInterno ?? string.Empty).Trim();
            producto.Nombre = nombreLimpio;
            producto.NombreCorto = (producto.NombreCorto ?? string.Empty).Trim();
            producto.Marca = (producto.Marca ?? string.Empty).Trim();
            producto.Categoria = categoriaLimpia;
            producto.CategoriasExtraJson = string.IsNullOrWhiteSpace(producto.CategoriasExtraJson) ? "[]" : producto.CategoriasExtraJson;
            producto.Familia = familiaLimpia;
            producto.FamiliasPorCategoriaJson = string.IsNullOrWhiteSpace(producto.FamiliasPorCategoriaJson) ? "{}" : producto.FamiliasPorCategoriaJson;
            producto.PrecioOferta = Math.Max(0m, producto.PrecioOferta);
            producto.ListasPreciosJson = string.IsNullOrWhiteSpace(producto.ListasPreciosJson) ? "[]" : producto.ListasPreciosJson;
            producto.StockMinimo = Math.Max(0, producto.StockMinimo);
            producto.ImagenArchivo = string.IsNullOrWhiteSpace(producto.ImagenArchivo)
                ? null
                : producto.ImagenArchivo.Trim();
            producto.Estado = true;

            _db.Productos.Add(producto);
            await _db.SaveChangesAsync();
            return producto;
        }

        await AppDbContext.AsegurarEsquemaPreciosAsync(_db);
        var existente = await _db.Productos.FindAsync(producto.ProductoID)
            ?? throw new KeyNotFoundException($"No se encontró el producto con ID {producto.ProductoID}.");

        existente.CodigoBarra = codigoLimpio;
        existente.CodigoInterno = (producto.CodigoInterno ?? string.Empty).Trim();
        existente.Nombre = nombreLimpio;
        existente.NombreCorto = (producto.NombreCorto ?? string.Empty).Trim();
        existente.Marca = (producto.Marca ?? string.Empty).Trim();
        existente.Categoria = categoriaLimpia;
        existente.CategoriasExtraJson = string.IsNullOrWhiteSpace(producto.CategoriasExtraJson) ? "[]" : producto.CategoriasExtraJson;
        existente.Familia = familiaLimpia;
        existente.FamiliasPorCategoriaJson = string.IsNullOrWhiteSpace(producto.FamiliasPorCategoriaJson) ? "{}" : producto.FamiliasPorCategoriaJson;
        existente.EsPesable = producto.EsPesable;
        existente.PrecioCosto = producto.PrecioCosto;
        existente.PrecioVenta = producto.PrecioVenta;
        existente.PrecioOferta = Math.Max(0m, producto.PrecioOferta);
        existente.OfertaActiva = producto.OfertaActiva;
        existente.ListasPreciosJson = string.IsNullOrWhiteSpace(producto.ListasPreciosJson) ? "[]" : producto.ListasPreciosJson;
        existente.Stock = producto.Stock;
        existente.StockMinimo = Math.Max(0, producto.StockMinimo);
        existente.ControlarStock = producto.ControlarStock;
        existente.FechaVencimiento = producto.FechaVencimiento;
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