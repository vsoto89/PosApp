using Microsoft.EntityFrameworkCore;
using SistemaPOS.Core.Data;
using SistemaPOS.Core.Helpers;
using SistemaPOS.Core.Models;

namespace SistemaPOS.Core.Services;

public sealed class ItemCarritoVenta
{
    public int ProductoID { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public int Cantidad { get; set; }
    public decimal PrecioUnitario { get; set; }
    public bool EsPesable { get; set; }

    public int Subtotal => (int)Math.Round(PrecioUnitario * Cantidad, MidpointRounding.AwayFromZero);
}

public sealed class DesglosePagoMultiple
{
    public int Efectivo { get; set; }
    public int Tarjeta { get; set; }
    public int Transferencia { get; set; }
    public int CreditoComercial { get; set; }
}

public sealed class VentaService
{
    private readonly AppDbContext _db;

    public VentaService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<Venta> GenerarTicketAsync(
        IReadOnlyCollection<ItemCarritoVenta> carrito,
        string vendedor,
        string usuarioOperador,
        string clienteNombre = "Consumidor Final",
        string clienteRut = "",
        int descuento = 0,
        int? ventaEnEsperaId = null)
    {
        if (carrito.Count == 0)
            throw new InvalidOperationException("El carrito no puede estar vacío.");

        await using var tr = await _db.Database.BeginTransactionAsync();

        try
        {
            DateTime ahora = DateTime.Now;

            int subTotal = carrito.Sum(i => i.Subtotal);
            int descuentoAplicado = Math.Clamp(descuento, 0, subTotal);
            int total = Math.Max(0, subTotal - descuentoAplicado);
            int neto = (int)Math.Round(total / 1.19m, MidpointRounding.AwayFromZero);
            int iva = total - neto;

            Venta? venta = null;
            if (ventaEnEsperaId is > 0)
            {
                venta = await _db.Ventas.FirstOrDefaultAsync(v => v.VentaID == ventaEnEsperaId.Value);
                if (venta is not null)
                {
                    var detallesPrevios = await _db.VentaDetalles
                        .Where(d => d.VentaID == venta.VentaID)
                        .ToListAsync();
                    if (detallesPrevios.Count > 0)
                        _db.VentaDetalles.RemoveRange(detallesPrevios);
                }
            }

            if (venta is null)
            {
                venta = new Venta();
                _db.Ventas.Add(venta);
            }

            int nroTicket = venta.NroTicket > 0
                ? venta.NroTicket
                : await ObtenerSiguienteNroTicketAsync();

            venta.CajaTurnoID = null;
            venta.NroTicket = nroTicket;
            venta.FechaTicket = ahora;
            venta.TipoDocumento = 0;
            venta.Documento = "Ticket de Atención";
            venta.NroDTE = nroTicket;
            venta.FecDoc = ahora;
            venta.SubTotal = subTotal;
            venta.Descuento = descuentoAplicado;
            venta.Neto = neto;
            venta.Iva = iva;
            venta.Total = total;
            venta.UsuarioOperador = string.IsNullOrWhiteSpace(usuarioOperador) ? vendedor : usuarioOperador.Trim();
            venta.Vendedor = string.IsNullOrWhiteSpace(vendedor) ? "Vendedor" : vendedor.Trim();
            venta.ClienteNombre = string.IsNullOrWhiteSpace(clienteNombre) ? "Consumidor Final" : clienteNombre.Trim();
            venta.ClienteRut = (clienteRut ?? string.Empty).Trim();
            venta.Estado = "Pendiente";
            venta.MedioPago = "Efectivo";
            venta.Vuelto = 0;

            await _db.SaveChangesAsync();

            foreach (var item in carrito)
            {
                var prod = await _db.Productos.FirstOrDefaultAsync(p => p.ProductoID == item.ProductoID);
                if (prod is null || !prod.Estado)
                    throw new InvalidOperationException($"El producto '{item.Nombre}' ya no está disponible.");

                if (prod.Stock < item.Cantidad)
                    throw new InvalidOperationException($"Stock insuficiente para '{prod.Nombre}'. Disponible: {prod.Stock}.");

                prod.Stock -= item.Cantidad;

                _db.VentaDetalles.Add(new VentaDetalle
                {
                    VentaID = venta.VentaID,
                    ProductoID = item.ProductoID,
                    NombreProducto = item.Nombre,
                    Cantidad = item.Cantidad,
                    PrecioUnitario = item.PrecioUnitario,
                    SubTotal = item.Subtotal,
                    Unidad = item.EsPesable ? "gr" : "UN"
                });
            }

            await _db.SaveChangesAsync();
            await tr.CommitAsync();
            return venta;
        }
        catch
        {
            await tr.RollbackAsync();
            throw;
        }
    }

    public async Task<List<Venta>> ObtenerTicketsPendientesAsync(string? filtro = null)
    {
        var lista = await _db.Ventas
            .AsNoTracking()
            .Where(v => v.Estado == "Pendiente")
            .OrderByDescending(v => v.FechaTicket)
            .ToListAsync();

        if (!string.IsNullOrWhiteSpace(filtro))
        {
            lista = lista
                .Where(v => BuscadorHelper.CoincidePorInicioDePalabra(
                    filtro,
                    v.NroTicket.ToString(),
                    v.ClienteNombre,
                    v.ClienteRut,
                    v.Vendedor))
                .ToList();
        }

        return lista;
    }

    public async Task<List<VentaDetalle>> ObtenerDetallesAsync(int ventaId)
    {
        return await _db.VentaDetalles
            .AsNoTracking()
            .Where(d => d.VentaID == ventaId)
            .OrderBy(d => d.VentaDetalleID)
            .ToListAsync();
    }

    public async Task AnularTicketPendienteAsync(int ventaId)
    {
        await using var tr = await _db.Database.BeginTransactionAsync();

        try
        {
            var venta = await _db.Ventas.FirstOrDefaultAsync(v => v.VentaID == ventaId);
            if (venta is null)
                throw new InvalidOperationException("El ticket ya no existe.");

            if (!string.Equals(venta.Estado, "Pendiente", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Solo se pueden anular tickets pendientes.");

            var detalles = await _db.VentaDetalles
                .Where(d => d.VentaID == ventaId)
                .ToListAsync();

            foreach (var det in detalles)
            {
                var prod = await _db.Productos.FirstOrDefaultAsync(p => p.ProductoID == det.ProductoID);
                if (prod is not null)
                {
                    prod.Stock += det.Cantidad;
                }
            }

            venta.Estado = "Anulado";
            await _db.SaveChangesAsync();
            await tr.CommitAsync();
        }
        catch
        {
            await tr.RollbackAsync();
            throw;
        }
    }

    public async Task<Venta> CobrarTicketAsync(
        int ventaId,
        int cajaTurnoId,
        int tipoDocumento,
        string medioPago,
        int pagaCon,
        DesglosePagoMultiple? pagoMultiple = null)
    {
        await using var tr = await _db.Database.BeginTransactionAsync();

        try
        {
            var venta = await _db.Ventas.FirstOrDefaultAsync(v => v.VentaID == ventaId);
            if (venta is null)
                throw new InvalidOperationException("El ticket seleccionado ya no existe.");

            if (!string.Equals(venta.Estado, "Pendiente", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"El ticket #{venta.NroTicket} ya fue procesado ({venta.Estado}).");

            var turno = await _db.CajaTurnos.FirstOrDefaultAsync(t => t.CajaTurnoID == cajaTurnoId && t.Estado == "Abierta");
            if (turno is null)
                throw new InvalidOperationException("No hay un turno de caja abierto para registrar el cobro.");

            int vuelto = 0;
            string medioLimpio = (medioPago ?? "Efectivo").Trim();

            if (medioLimpio.Contains("EFECTIVO", StringComparison.OrdinalIgnoreCase))
            {
                int efectivoRecibido = pagaCon > 0 ? pagaCon : venta.Total;
                if (efectivoRecibido < venta.Total)
                    throw new InvalidOperationException("El monto recibido en efectivo es menor al total a cobrar.");

                vuelto = efectivoRecibido - venta.Total;
                turno.MontoEfectivoVentas += venta.Total;
            }
            else if (medioLimpio.Contains("CRÉDITO COMERCIAL", StringComparison.OrdinalIgnoreCase) ||
                     medioLimpio.Contains("CREDITO COMERCIAL", StringComparison.OrdinalIgnoreCase) ||
                     medioLimpio.Contains("PLAZO", StringComparison.OrdinalIgnoreCase))
            {
                turno.MontoCreditoComercial += venta.Total;
            }
            else if (medioLimpio.Contains("DÉBITO", StringComparison.OrdinalIgnoreCase) ||
                     medioLimpio.Contains("DEBITO", StringComparison.OrdinalIgnoreCase) ||
                     medioLimpio.Contains("CRÉDITO", StringComparison.OrdinalIgnoreCase) ||
                     medioLimpio.Contains("CREDITO", StringComparison.OrdinalIgnoreCase))
            {
                turno.MontoTarjetaVentas += venta.Total;
            }
            else if (medioLimpio.Contains("TRANSFERENCIA", StringComparison.OrdinalIgnoreCase))
            {
                turno.MontoTransferenciaVentas += venta.Total;
            }
            else if (medioLimpio.Contains("MÚLTIPLE", StringComparison.OrdinalIgnoreCase) ||
                     medioLimpio.Contains("MULTIPLE", StringComparison.OrdinalIgnoreCase))
            {
                if (pagoMultiple is null)
                    throw new InvalidOperationException("Debe indicar el desglose del pago múltiple.");

                int sumaMultiple = pagoMultiple.Efectivo + pagoMultiple.Tarjeta +
                                   pagoMultiple.Transferencia + pagoMultiple.CreditoComercial;
                if (sumaMultiple < venta.Total)
                    throw new InvalidOperationException("La suma del pago múltiple es menor al total del ticket.");

                vuelto = sumaMultiple - venta.Total;
                int efectivoNeto = Math.Max(0, pagoMultiple.Efectivo - vuelto);

                turno.MontoEfectivoVentas += efectivoNeto;
                turno.MontoTarjetaVentas += pagoMultiple.Tarjeta;
                turno.MontoTransferenciaVentas += pagoMultiple.Transferencia;
                turno.MontoCreditoComercial += pagoMultiple.CreditoComercial;
            }
            else
            {
                turno.MontoEfectivoVentas += venta.Total;
            }

            int nroDte = await ObtenerSiguienteNroDteAsync(tipoDocumento);

            venta.CajaTurnoID = cajaTurnoId;
            venta.TipoDocumento = tipoDocumento;
            venta.Documento = tipoDocumento switch
            {
                33 => "Factura Electrónica",
                39 => "Boleta Electrónica",
                _ => "Ticket de Atención"
            };
            venta.NroDTE = nroDte;
            venta.FecDoc = DateTime.Now;
            venta.Estado = "Emitido";
            venta.MedioPago = medioLimpio;
            venta.Vuelto = vuelto;

            await _db.SaveChangesAsync();
            await tr.CommitAsync();
            return venta;
        }
        catch
        {
            await tr.RollbackAsync();
            throw;
        }
    }

    private async Task<int> ObtenerSiguienteNroTicketAsync()
    {
        const int limite = 999999;
        int ultimo = await _db.Ventas
            .Where(v => v.NroTicket > 0)
            .OrderByDescending(v => v.VentaID)
            .Select(v => v.NroTicket)
            .FirstOrDefaultAsync();

        return (ultimo <= 0 || ultimo >= limite) ? 1 : ultimo + 1;
    }

    private async Task<int> ObtenerSiguienteNroDteAsync(int tipoDocumento)
    {
        if (tipoDocumento <= 0)
            return 0;

        int ultimo = await _db.Ventas
            .Where(v => v.TipoDocumento == tipoDocumento && v.Estado == "Emitido")
            .OrderByDescending(v => v.NroDTE)
            .Select(v => v.NroDTE)
            .FirstOrDefaultAsync();

        return ultimo + 1;
    }

    public async Task<List<Venta>> ObtenerTicketsVendedorAsync(
        string? vendedor,
        DateTime fecha,
        string? estadoFiltro = null,
        string? busqueda = null)
    {
        DateTime inicio = fecha.Date;
        DateTime fin = inicio.AddDays(1);

        var query = _db.Ventas
            .AsNoTracking()
            .Where(v => v.FecDoc >= inicio && v.FecDoc < fin)
            .Where(v => v.Estado == "Pendiente" || v.Estado == "Emitido" || v.Estado == "Anulado");

        if (!string.IsNullOrWhiteSpace(vendedor) &&
            !string.Equals(vendedor.Trim(), "Todos", StringComparison.OrdinalIgnoreCase))
        {
            string vendLimpio = vendedor.Trim();
            query = query.Where(v => v.Vendedor == vendLimpio || v.UsuarioOperador == vendLimpio);
        }

        if (!string.IsNullOrWhiteSpace(estadoFiltro) &&
            !string.Equals(estadoFiltro.Trim(), "Todos", StringComparison.OrdinalIgnoreCase))
        {
            string est = estadoFiltro.Trim();
            query = query.Where(v => v.Estado == est);
        }

        var lista = await query
            .OrderByDescending(v => v.FecDoc)
            .ToListAsync();

        if (!string.IsNullOrWhiteSpace(busqueda))
        {
            lista = lista
                .Where(v => BuscadorHelper.CoincidePorInicioDePalabra(
                    busqueda,
                    v.NroTicket.ToString(),
                    v.ClienteNombre,
                    v.Vendedor,
                    v.Documento))
                .ToList();
        }

        return lista;
    }

    public async Task<Venta> GuardarVentaEnEsperaAsync(
        IReadOnlyCollection<ItemCarritoVenta> carrito,
        string vendedor,
        string usuarioOperador,
        string referenciaCliente,
        int? ventaIdExistente = null)
    {
        if (carrito.Count == 0)
            throw new InvalidOperationException("El carrito está vacío.");

        await using var tr = await _db.Database.BeginTransactionAsync();

        try
        {
            DateTime ahora = DateTime.Now;
            int total = carrito.Sum(i => i.Subtotal);
            int neto = (int)Math.Round(total / 1.19m, MidpointRounding.AwayFromZero);
            int iva = total - neto;

            Venta? venta = null;
            if (ventaIdExistente is > 0)
            {
                venta = await _db.Ventas.FirstOrDefaultAsync(v => v.VentaID == ventaIdExistente.Value);
                if (venta is not null)
                {
                    var detallesAntiguos = await _db.VentaDetalles
                        .Where(d => d.VentaID == venta.VentaID)
                        .ToListAsync();
                    if (detallesAntiguos.Count > 0)
                        _db.VentaDetalles.RemoveRange(detallesAntiguos);
                }
            }

            if (venta is null)
            {
                venta = new Venta();
                _db.Ventas.Add(venta);
            }

            string refLimpia = string.IsNullOrWhiteSpace(referenciaCliente)
                ? "Cliente en sala"
                : referenciaCliente.Trim();

            int nroTicket = venta.NroTicket > 0
                ? venta.NroTicket
                : await ObtenerSiguienteNroTicketAsync();

            venta.CajaTurnoID = null;
            venta.NroTicket = nroTicket;
            venta.FechaTicket = ahora;
            venta.TipoDocumento = 0;
            venta.Documento = "Venta en Espera";
            venta.NroDTE = nroTicket;
            venta.FecDoc = ahora;
            venta.SubTotal = total;
            venta.Descuento = 0;
            venta.Neto = neto;
            venta.Iva = iva;
            venta.Total = total;
            venta.UsuarioOperador = string.IsNullOrWhiteSpace(usuarioOperador) ? vendedor : usuarioOperador.Trim();
            venta.Vendedor = string.IsNullOrWhiteSpace(vendedor) ? "Vendedor" : vendedor.Trim();
            venta.ClienteNombre = refLimpia;
            venta.ClienteRut = string.Empty;
            venta.Estado = "EnEspera";
            venta.MedioPago = "Efectivo";
            venta.Vuelto = 0;

            await _db.SaveChangesAsync();

            foreach (var item in carrito)
            {
                _db.VentaDetalles.Add(new VentaDetalle
                {
                    VentaID = venta.VentaID,
                    ProductoID = item.ProductoID,
                    NombreProducto = item.Nombre,
                    Cantidad = item.Cantidad,
                    PrecioUnitario = item.PrecioUnitario,
                    SubTotal = item.Subtotal,
                    Unidad = item.EsPesable ? "gr" : "UN"
                });
            }

            await _db.SaveChangesAsync();
            await tr.CommitAsync();
            return venta;
        }
        catch
        {
            await tr.RollbackAsync();
            throw;
        }
    }

    public async Task<List<Venta>> ObtenerVentasEnEsperaAsync(string? vendedor = null)
    {
        DateTime limite = DateTime.Today;

        var query = _db.Ventas
            .AsNoTracking()
            .Where(v => (v.Estado == "EnEspera" || v.Estado == "EnUso") && v.FecDoc >= limite);

        if (!string.IsNullOrWhiteSpace(vendedor) &&
            !string.Equals(vendedor.Trim(), "Todos", StringComparison.OrdinalIgnoreCase))
        {
            string vendLimpio = vendedor.Trim();
            query = query.Where(v => v.Vendedor == vendLimpio);
        }

        return await query
            .OrderByDescending(v => v.FecDoc)
            .ToListAsync();
    }

    public async Task<(bool Exito, string Mensaje, Venta? Venta, List<VentaDetalle> Detalles)> RecuperarVentaEnEsperaAsync(
        int ventaId,
        string vendedorActual)
    {
        var venta = await _db.Ventas.FirstOrDefaultAsync(v => v.VentaID == ventaId);
        if (venta is null)
            return (false, "La venta seleccionada ya no existe.", null, []);

        if (venta.Estado != "EnEspera" && venta.Estado != "EnUso")
            return (false, $"La venta ya fue procesada ({venta.Estado}).", null, []);

        if (!string.Equals(venta.Vendedor, vendedorActual.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return (false, $"Esta venta pertenece a '{venta.Vendedor}'. Solo dicho vendedor puede reanudarla.", null, []);
        }

        venta.Estado = "EnUso";
        venta.UsuarioOperador = vendedorActual.Trim();
        await _db.SaveChangesAsync();

        var detalles = await _db.VentaDetalles
            .AsNoTracking()
            .Where(d => d.VentaID == ventaId)
            .OrderBy(d => d.VentaDetalleID)
            .ToListAsync();

        return (true, "OK", venta, detalles);
    }

    public async Task DescartarVentaEnEsperaAsync(int ventaId)
    {
        var venta = await _db.Ventas.FirstOrDefaultAsync(v => v.VentaID == ventaId);
        if (venta is null)
            return;

        if (venta.Estado is "EnEspera" or "EnUso")
        {
            venta.Estado = "Anulado";
            await _db.SaveChangesAsync();
        }
    }
}
