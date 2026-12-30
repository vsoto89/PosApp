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

    public async Task<List<Proveedor>> ObtenerProveedoresAsync(string? filtro = null)
    {
        var lista = await _db.Proveedores
            .AsNoTracking()
            .Where(p => p.Activo)
            .OrderBy(p => p.Nombre)
            .ToListAsync();

        if (!string.IsNullOrWhiteSpace(filtro))
        {
            string f = filtro.Trim();
            string fRut = RutHelper.Limpiar(f);
            lista = lista.Where(p =>
                BuscadorHelper.CoincidePorInicioDePalabra(f, p.Nombre, p.Giro) ||
                (!string.IsNullOrWhiteSpace(fRut) &&
                 RutHelper.Limpiar(p.Rut).Contains(fRut, StringComparison.OrdinalIgnoreCase))
            ).ToList();
        }

        return lista;
    }

    public async Task<Proveedor?> BuscarProveedorPorRutAsync(string rut)
    {
        string rutFormateado = RutHelper.FormatearEnVivo(rut);
        if (string.IsNullOrWhiteSpace(rutFormateado))
            return null;

        return await _db.Proveedores
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Rut == rutFormateado && p.Activo);
    }

    public async Task<List<Compra>> ObtenerComprasAsync(
        DateTime? fechaDesde = null,
        DateTime? fechaHasta = null,
        string? tipoCompra = null,
        string? busqueda = null,
        string? estado = null)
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

        if (!string.IsNullOrWhiteSpace(estado) &&
            !string.Equals(estado, "Todos", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(c => c.Estado == estado);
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

    public async Task<List<Compra>> ObtenerLibroComprasAsync(
        DateTime fechaDesde,
        DateTime fechaHasta,
        int? tipoDocumento = null,
        string? busqueda = null)
    {
        DateTime inicio = fechaDesde.Date;
        DateTime fin = fechaHasta.Date.AddDays(1);

        var query = _db.Compras
            .AsNoTracking()
            .Where(c => c.Fecha >= inicio && c.Fecha < fin)
            .Where(c => c.Estado == "Recibida")
            .Where(c => c.TipoDocumento == 33 || c.TipoDocumento == 34 || c.TipoDocumento == 61 || c.TipoDocumento == 56);

        if (tipoDocumento.HasValue)
            query = query.Where(c => c.TipoDocumento == tipoDocumento.Value);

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
                    c.CategoriaGasto ?? string.Empty))
                .ToList();
        }

        return lista;
    }

    public async Task<int> ObtenerIvaDebitoVentasAsync(DateTime fechaDesde, DateTime fechaHasta)
    {
        DateTime inicio = fechaDesde.Date;
        DateTime fin = fechaHasta.Date.AddDays(1);

        int positivos = await _db.Ventas
            .AsNoTracking()
            .Where(v => v.FecDoc >= inicio && v.FecDoc < fin && v.Estado == "Emitido")
            .Where(v => v.TipoDocumento == 39 || v.TipoDocumento == 33 || (v.TipoDocumento == 56 && (v.CodRef == 1 || v.CodRef == 3)))
            .SumAsync(v => v.Iva);

        int ncParciales = await _db.Ventas
            .AsNoTracking()
            .Where(v => v.FecDoc >= inicio && v.FecDoc < fin && v.Estado == "Emitido" && v.TipoDocumento == 61 && v.CodRef == 3)
            .SumAsync(v => v.Iva);

        return positivos - ncParciales;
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
        compra.ProveedorRut = string.IsNullOrWhiteSpace(compra.ProveedorRut)
            ? string.Empty
            : RutHelper.FormatearEnVivo(compra.ProveedorRut);
        compra.Observacion = string.IsNullOrWhiteSpace(compra.Observacion) ? null : compra.Observacion.Trim();

        await using var tr = await _db.Database.BeginTransactionAsync();
        try
        {
            if (!string.IsNullOrWhiteSpace(compra.ProveedorRut))
            {
                var provExistente = await _db.Proveedores
                    .FirstOrDefaultAsync(p => p.Rut == compra.ProveedorRut);

                if (provExistente is null)
                {
                    _db.Proveedores.Add(new Proveedor
                    {
                        Rut = compra.ProveedorRut,
                        Nombre = compra.ProveedorNombre,
                        Activo = true,
                        FechaRegistro = DateTime.Now
                    });
                }
                else if (string.IsNullOrWhiteSpace(provExistente.Nombre))
                {
                    provExistente.Nombre = compra.ProveedorNombre;
                }
            }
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

    public async Task ActualizarEncabezadoCompraAsync(
        int compraId,
        int folioDocumento,
        string proveedorRut,
        string proveedorNombre,
        string formaPago)
    {
        if (folioDocumento <= 0)
            throw new InvalidOperationException("El N° de Folio debe ser mayor a 0.");

        string rutFormateado = RutHelper.FormatearEnVivo(proveedorRut);
        if (string.IsNullOrWhiteSpace(rutFormateado) || !RutHelper.EsValido(rutFormateado))
            throw new InvalidOperationException("El RUT del proveedor no es válido.");

        string nombreLimpio = (proveedorNombre ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(nombreLimpio))
            throw new InvalidOperationException("El nombre del proveedor es obligatorio.");

        var compra = await _db.Compras.FirstOrDefaultAsync(c => c.CompraID == compraId);
        if (compra is null)
            throw new InvalidOperationException("La recepción ya no existe.");

        if (!string.Equals(compra.Estado, "Recibida", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Solo se pueden editar recepciones en estado Recibida.");

        compra.FolioDocumento = folioDocumento;
        compra.ProveedorRut = rutFormateado;
        compra.ProveedorNombre = nombreLimpio;
        compra.FormaPago = string.IsNullOrWhiteSpace(formaPago) ? compra.FormaPago : formaPago.Trim();

        var provExistente = await _db.Proveedores.FirstOrDefaultAsync(p => p.Rut == rutFormateado);
        if (provExistente is null)
        {
            _db.Proveedores.Add(new Proveedor
            {
                Rut = rutFormateado,
                Nombre = nombreLimpio,
                Activo = true,
                FechaRegistro = DateTime.Now
            });
        }

        await _db.SaveChangesAsync();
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
