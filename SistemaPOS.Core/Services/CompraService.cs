using Microsoft.EntityFrameworkCore;
using SistemaPOS.Core.Data;
using SistemaPOS.Core.Helpers;
using SistemaPOS.Core.Models;

namespace SistemaPOS.Core.Services;

public sealed class CompraService
{
    private readonly AppDbContext _db;

    public CompraService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<List<Compra>> ObtenerComprasAsync(
        DateTime? fechaDesde = null,
        DateTime? fechaHasta = null,
        string? tipoCompra = null,
        string? busqueda = null)
    {
        var query = _db.Compras.AsNoTracking().AsQueryable();

        if (fechaDesde.HasValue)
            query = query.Where(c => c.Fecha >= fechaDesde.Value.Date);

        if (fechaHasta.HasValue)
            query = query.Where(c => c.Fecha < fechaHasta.Value.Date.AddDays(1));

        if (!string.IsNullOrWhiteSpace(tipoCompra) &&
            !string.Equals(tipoCompra, "Todos", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(c => c.TipoCompra == tipoCompra);
        }

        var lista = await query
            .OrderByDescending(c => c.Fecha)
            .ThenByDescending(c => c.CompraID)
            .ToListAsync();

        if (!string.IsNullOrWhiteSpace(busqueda))
        {
            lista = lista
                .Where(c => BuscadorHelper.CoincidePorInicioDePalabra(
                    busqueda,
                    c.FolioDocumento.ToString(),
                    c.ProveedorNombre,
                    c.ProveedorRut,
                    c.Documento,
                    c.CategoriaGasto ?? string.Empty,
                    c.Observacion ?? string.Empty))
                .ToList();
        }

        return lista;
    }

    public async Task<List<CompraDetalle>> ObtenerDetallesAsync(int compraId)
    {
        return await _db.CompraDetalles
            .AsNoTracking()
            .Where(d => d.CompraID == compraId)
            .OrderBy(d => d.CompraDetalleID)
            .ToListAsync();
    }

    public async Task<Compra> RegistrarCompraAsync(
        Compra compra,
        IReadOnlyList<CompraDetalle> detalles,
        bool actualizarCostoProducto,
        bool afectaIva)
    {
        if (string.IsNullOrWhiteSpace(compra.ProveedorNombre))
            throw new InvalidOperationException("Debes indicar el nombre del proveedor o comercio.");

        if (detalles.Count == 0)
            throw new InvalidOperationException("Debes agregar al menos un producto o ítem de gasto.");

        int neto = detalles.Sum(d => d.SubTotalNeto);
        if (neto <= 0)
            throw new InvalidOperationException("El monto total de la recepción debe ser mayor a $0.");

        int iva = afectaIva ? (int)Math.Round(neto * 0.19m, MidpointRounding.AwayFromZero) : 0;
        int total = neto + iva;

        compra.Neto = neto;
        compra.Iva = iva;
        compra.Total = total;
        compra.Estado = "Recibida";
        compra.Fecha = DateTime.Now;
        compra.ProveedorNombre = compra.ProveedorNombre.Trim();
        compra.ProveedorRut = compra.ProveedorRut?.Trim() ?? string.Empty;
        compra.Observacion = string.IsNullOrWhiteSpace(compra.Observacion) ? null : compra.Observacion.Trim();

        await using var tr = await _db.Database.BeginTransactionAsync();
        try
        {
            if (string.Equals(compra.TipoCompra, "Mercaderia", StringComparison.OrdinalIgnoreCase))
            {
                var ids = detalles
                    .Where(d => d.ProductoID.HasValue && d.ProductoID.Value > 0)
                    .Select(d => d.ProductoID!.Value)
                    .Distinct()
                    .ToList();

                var productos = await _db.Productos
                    .Where(p => ids.Contains(p.ProductoID))
                    .ToDictionaryAsync(p => p.ProductoID);

                foreach (var det in detalles)
                {
                    if (det.ProductoID is > 0 && productos.TryGetValue(det.ProductoID.Value, out var prod))
                    {
                        prod.Stock += det.Cantidad;
                        if (actualizarCostoProducto && det.CostoUnitarioNeto > 0)
                            prod.PrecioCosto = det.CostoUnitarioNeto;
                    }
                }
            }

            foreach (var det in detalles)
                compra.Detalles.Add(det);

            _db.Compras.Add(compra);
            await _db.SaveChangesAsync();
            await tr.CommitAsync();
            return compra;
        }
        catch
        {
            await tr.RollbackAsync();
            throw;
        }
    }

    public async Task AnularCompraAsync(int compraId)
    {
        await using var tr = await _db.Database.BeginTransactionAsync();
        try
        {
            var compra = await _db.Compras
                .Include(c => c.Detalles)
                .FirstOrDefaultAsync(c => c.CompraID == compraId)
                ?? throw new InvalidOperationException("No se encontró la compra.");

            if (string.Equals(compra.Estado, "Anulada", StringComparison.OrdinalIgnoreCase))
                return;

            if (string.Equals(compra.TipoCompra, "Mercaderia", StringComparison.OrdinalIgnoreCase))
            {
                var ids = compra.Detalles
                    .Where(d => d.ProductoID.HasValue && d.ProductoID.Value > 0)
                    .Select(d => d.ProductoID!.Value)
                    .Distinct()
                    .ToList();

                var productos = await _db.Productos
                    .Where(p => ids.Contains(p.ProductoID))
                    .ToDictionaryAsync(p => p.ProductoID);

                foreach (var det in compra.Detalles)
                {
                    if (det.ProductoID is > 0 && productos.TryGetValue(det.ProductoID.Value, out var prod))
                        prod.Stock = Math.Max(0, prod.Stock - det.Cantidad);
                }
            }

            compra.Estado = "Anulada";
            await _db.SaveChangesAsync();
            await tr.CommitAsync();
        }
        catch
        {
            await tr.RollbackAsync();
            throw;
        }
    }
}
