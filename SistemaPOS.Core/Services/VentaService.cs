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

public sealed record ItemDevolucionNotaCredito(
    int ProductoID,
    string NombreProducto,
    int CantidadDevolver,
    decimal PrecioUnitario,
    int SubTotal,
    string Unidad);

public sealed record SaldoNotaCreditoInfo(
    int TotalOriginal,
    int MontoYaAcreditado,
    int SaldoDisponible,
    Dictionary<int, int> CantidadesYaDevueltas);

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
        int? ventaEnEsperaId = null,
        int? clienteId = null)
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
            venta.ClienteID = clienteId;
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

                if (prod.ControlarStock)
                {
                    if (prod.Stock < item.Cantidad)
                        throw new InvalidOperationException($"Stock insuficiente para '{prod.Nombre}'. Disponible: {prod.Stock}.");

                    prod.Stock -= item.Cantidad;
                }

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

            if (venta.DocReferenciaTipo != 900)
            {
                var detalles = await _db.VentaDetalles
                    .Where(d => d.VentaID == ventaId)
                    .ToListAsync();

                foreach (var det in detalles)
                {
                    var prod = await _db.Productos.FirstOrDefaultAsync(p => p.ProductoID == det.ProductoID);
                    if (prod is not null && prod.ControlarStock)
                    {
                        prod.Stock += det.Cantidad;
                    }
                }

                var pedidoAsociado = await _db.Pedidos.FirstOrDefaultAsync(p => p.VentaID == venta.VentaID);
                if (pedidoAsociado is not null)
                    pedidoAsociado.Estado = "Cancelado";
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
            int montoACredito = 0;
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
                montoACredito = venta.Total;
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

                montoACredito = pagoMultiple.CreditoComercial;
                turno.MontoEfectivoVentas += efectivoNeto;
                turno.MontoTarjetaVentas += pagoMultiple.Tarjeta;
                turno.MontoTransferenciaVentas += pagoMultiple.Transferencia;
                turno.MontoCreditoComercial += pagoMultiple.CreditoComercial;
            }
            else
            {
                turno.MontoEfectivoVentas += venta.Total;
            }

            if (montoACredito > 0)
            {
                if (venta.ClienteID is not > 0)
                    throw new InvalidOperationException("Para vender con A Plazo (Crédito Local), debes asociar un cliente registrado.");

                var cliente = await _db.Clientes.FirstOrDefaultAsync(c => c.ClienteID == venta.ClienteID.Value);
                if (cliente is null || !cliente.Activo)
                    throw new InvalidOperationException("El cliente asociado no existe o está inactivo.");

                if (!cliente.TieneCredito)
                    throw new InvalidOperationException($"El cliente '{cliente.Nombre}' no tiene Crédito Local habilitado en su ficha.");

                int deudaActual = await _db.CuentasPorCobrar
                    .Where(c => c.ClienteID == cliente.ClienteID && (c.Estado == "Pendiente" || c.Estado == "Parcial"))
                    .SumAsync(c => (int?)c.SaldoPendiente) ?? 0;

                if (cliente.LimiteCredito > 0 && (deudaActual + montoACredito) > cliente.LimiteCredito)
                {
                    int disponible = Math.Max(0, cliente.LimiteCredito - deudaActual);
                    throw new InvalidOperationException(
                        $"El monto a crédito ({MonedaHelper.Formatear(montoACredito, conSigno: true)}) supera el cupo disponible de '{cliente.Nombre}'.\n" +
                        $"Límite: {MonedaHelper.Formatear(cliente.LimiteCredito, conSigno: true)} | Deuda actual: {MonedaHelper.Formatear(deudaActual, conSigno: true)} | Disponible: {MonedaHelper.Formatear(disponible, conSigno: true)}.");
                }

                int diasPlazo = cliente.DiasPlazo > 0 ? cliente.DiasPlazo : 30;
                _db.CuentasPorCobrar.Add(new CuentaPorCobrar
                {
                    ClienteID = cliente.ClienteID,
                    VentaID = venta.VentaID,
                    FechaEmision = DateTime.Now,
                    FechaVencimiento = DateTime.Now.AddDays(diasPlazo),
                    MontoOriginal = montoACredito,
                    MontoPagado = 0,
                    SaldoPendiente = montoACredito,
                    Estado = "Pendiente",
                    Observacion = $"Generada desde Caja ({NormalizarMedioPago(medioLimpio)})"
                });
            }

            if (venta.DocReferenciaTipo == 900 && venta.VentaReferenciaID is > 0)
            {
                venta.CajaTurnoID = cajaTurnoId;
                venta.TipoDocumento = 0;
                venta.Documento = $"Comprobante Abono Pedido #{venta.DocReferenciaFolio:0000}";
                venta.NroDTE = venta.NroTicket;
                venta.FecDoc = DateTime.Now;
                venta.Estado = "Emitido";
                venta.MedioPago = NormalizarMedioPago(medioLimpio);
                venta.Vuelto = vuelto;

                var pedidoAbono = await _db.Pedidos.FirstOrDefaultAsync(p => p.PedidoID == venta.VentaReferenciaID.Value);
                if (pedidoAbono is not null)
                {
                    pedidoAbono.Abono += venta.Total;
                    pedidoAbono.SaldoPendiente = Math.Max(0, pedidoAbono.Total - pedidoAbono.Abono);
                    venta.SubTotal = pedidoAbono.Total;
                    venta.Descuento = pedidoAbono.Abono;
                }
            }
            else
            {
                int nroDte = await ObtenerSiguienteNroDteAsync(tipoDocumento);

                venta.CajaTurnoID = cajaTurnoId;
                venta.TipoDocumento = tipoDocumento;
                venta.Documento = tipoDocumento switch
                {
                    33 => "Factura Electrónica",
                    39 => "Boleta Electrónica",
                    52 => "Guía de Despacho Electrónica",
                    61 => "Nota de Crédito Electrónica",
                    56 => "Nota de Débito Electrónica",
                    _ => "Ticket de Atención"
                };
                venta.NroDTE = nroDte;
                venta.FecDoc = DateTime.Now;
                venta.Estado = "Emitido";
                venta.MedioPago = NormalizarMedioPago(medioLimpio);
                venta.Vuelto = vuelto;

                var pedidoAsociado = await _db.Pedidos.FirstOrDefaultAsync(p => p.VentaID == venta.VentaID);
                if (pedidoAsociado is not null)
                {
                    if (pedidoAsociado.Abono > 0)
                    {
                        int totalReal = pedidoAsociado.Total;
                        int netoReal = (int)Math.Round(totalReal / 1.19m, MidpointRounding.AwayFromZero);
                        venta.SubTotal = totalReal;
                        venta.Descuento = 0;
                        venta.Neto = netoReal;
                        venta.Iva = totalReal - netoReal;
                        venta.Total = totalReal;
                    }

                    pedidoAsociado.SaldoPendiente = 0;
                    pedidoAsociado.FechaEntrega = DateTime.Now;
                    pedidoAsociado.Estado = tipoDocumento switch
                    {
                        52 => "Despachado",
                        33 => "Facturado",
                        _ => "Pagado"
                    };
                }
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

        bool existenRangos = await _db.Folios.AnyAsync(f => f.TipoDocumento == tipoDocumento);
        if (existenRangos)
        {
            var rango = await _db.Folios
                .Where(f => f.TipoDocumento == tipoDocumento && f.Activo && f.UltimoUsado < f.Hasta)
                .OrderBy(f => f.Desde)
                .FirstOrDefaultAsync();

            if (rango is null)
                throw new InvalidOperationException(
                    $"No quedan folios disponibles para {FolioService.ObtenerNombreDocumento(tipoDocumento)}. Ingresa un nuevo rango en Control de Folios.");

            int siguiente = rango.UltimoUsado < rango.Desde ? rango.Desde : rango.UltimoUsado + 1;
            rango.UltimoUsado = siguiente;
            if (rango.UltimoUsado >= rango.Hasta)
                rango.Activo = false;

            return siguiente;
        }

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

    public async Task<List<Venta>> ObtenerLibroVentasAsync(
        DateTime fechaDesde,
        DateTime fechaHasta,
        int? tipoDocumento = null,
        string? estado = null,
        string? busqueda = null)
    {
        DateTime inicio = fechaDesde.Date;
        DateTime fin = fechaHasta.Date.AddDays(1);

        var query = _db.Ventas
            .AsNoTracking()
            .Where(v => v.FecDoc >= inicio && v.FecDoc < fin)
            .Where(v => v.DocReferenciaTipo != 900)
            .Where(v => v.TipoDocumento == 39 || v.TipoDocumento == 33 || v.TipoDocumento == 52 || v.TipoDocumento == 61 || v.TipoDocumento == 56)
            .Where(v => v.Estado == "Emitido" || (v.Estado == "Anulado" && v.NroDTE > 0));

        if (tipoDocumento.HasValue)
            query = query.Where(v => v.TipoDocumento == tipoDocumento.Value);

        if (!string.IsNullOrWhiteSpace(estado) &&
            !string.Equals(estado.Trim(), "Todos", StringComparison.OrdinalIgnoreCase))
        {
            string est = estado.Trim();
            query = query.Where(v => v.Estado == est);
        }

        var lista = await query
            .OrderByDescending(v => v.FecDoc)
            .ThenByDescending(v => v.VentaID)
            .ToListAsync();

        if (!string.IsNullOrWhiteSpace(busqueda))
        {
            lista = lista
                .Where(v => BuscadorHelper.CoincidePorInicioDePalabra(
                    busqueda,
                    v.NroTicket.ToString(),
                    v.NroDTE.ToString(),
                    v.ClienteNombre,
                    v.ClienteRut,
                    v.Vendedor,
                    v.Documento,
                    v.MedioPago))
                .ToList();
        }

        return lista;
    }

    public Task<Venta> EmitirNotaCreditoAsync(
        int ventaOrigenId,
        int codRef,
        string razonRef,
        int montoCorreccionBruto,
        string usuarioOperador,
        bool devolverStock,
        IReadOnlyList<ItemDevolucionNotaCredito>? itemsDevolucion = null)
        => EmitirNotaAjusteAsync(ventaOrigenId, 61, codRef, razonRef, montoCorreccionBruto, usuarioOperador, devolverStock, itemsDevolucion);

    public async Task<SaldoNotaCreditoInfo> ObtenerSaldoNotaCreditoAsync(int ventaOrigenId)
    {
        var origen = await _db.Ventas
            .AsNoTracking()
            .FirstOrDefaultAsync(v => v.VentaID == ventaOrigenId)
            ?? throw new InvalidOperationException("No se encontró el documento.");

        var ncsPrevias = await _db.Ventas
            .AsNoTracking()
            .Include(v => v.Detalles)
            .Where(v => v.VentaReferenciaID == ventaOrigenId
                     && v.TipoDocumento == 61
                     && v.Estado == "Emitido"
                     && (v.CodRef == 1 || v.CodRef == 3))
            .ToListAsync();

        int acreditado = ncsPrevias.Sum(v => v.Total);
        int saldo = Math.Max(0, origen.Total - acreditado);

        var devueltas = ncsPrevias
            .SelectMany(v => v.Detalles)
            .GroupBy(d => d.ProductoID)
            .ToDictionary(g => g.Key, g => g.Sum(d => d.Cantidad));

        return new SaldoNotaCreditoInfo(origen.Total, acreditado, saldo, devueltas);
    }

    public async Task<Venta> EmitirNotaAjusteAsync(
        int ventaOrigenId,
        int tipoDocumentoNota,
        int codRef,
        string razonRef,
        int montoCorreccionBruto,
        string usuarioOperador,
        bool devolverStock,
        IReadOnlyList<ItemDevolucionNotaCredito>? itemsDevolucion = null)
    {
        if (tipoDocumentoNota is not (61 or 56))
            throw new InvalidOperationException("Solo se admiten Notas de Crédito (61) o Notas de Débito (56).");

        if (codRef is not (1 or 2 or 3))
            throw new InvalidOperationException("El código de referencia debe ser 1 (Anula), 2 (Corrige texto) o 3 (Corrige montos).");

        if (string.IsNullOrWhiteSpace(razonRef))
            throw new InvalidOperationException("Debes indicar el motivo del documento.");

        await using var tr = await _db.Database.BeginTransactionAsync();
        try
        {
            var origen = await _db.Ventas
                .Include(v => v.Detalles)
                .FirstOrDefaultAsync(v => v.VentaID == ventaOrigenId)
                ?? throw new InvalidOperationException("No se encontró el documento de referencia.");

            if (!string.Equals(origen.Estado, "Emitido", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Solo se puede emitir una nota sobre un documento en estado Emitido.");

            if (tipoDocumentoNota == 61 && origen.TipoDocumento is not (39 or 33))
                throw new InvalidOperationException("La Nota de Crédito solo puede referenciar Boletas (39) o Facturas (33).");

            if (tipoDocumentoNota == 56 && origen.TipoDocumento is not (39 or 33 or 61))
                throw new InvalidOperationException("La Nota de Débito solo puede referenciar Boletas (39), Facturas (33) o Notas de Crédito (61).");

            int saldoDisponibleNc = origen.Total;
            int montoYaAcreditado = 0;
            Dictionary<int, int> yaDevueltas = [];

            if (tipoDocumentoNota == 61)
            {
                var ncsPrevias = await _db.Ventas
                    .Include(v => v.Detalles)
                    .Where(v => v.VentaReferenciaID == ventaOrigenId
                             && v.TipoDocumento == 61
                             && v.Estado == "Emitido"
                             && (v.CodRef == 1 || v.CodRef == 3))
                    .ToListAsync();

                montoYaAcreditado = ncsPrevias.Sum(v => v.Total);
                saldoDisponibleNc = Math.Max(0, origen.Total - montoYaAcreditado);
                yaDevueltas = ncsPrevias
                    .SelectMany(v => v.Detalles)
                    .GroupBy(d => d.ProductoID)
                    .ToDictionary(g => g.Key, g => g.Sum(d => d.Cantidad));

                if (codRef == 1 && montoYaAcreditado > 0)
                    throw new InvalidOperationException($"Este documento ya tiene Notas de Crédito previas por {montoYaAcreditado:N0}. Usa la opción 3 por el saldo disponible ({saldoDisponibleNc:N0}).");
            }

            int folioNota = await ObtenerSiguienteNroDteAsync(tipoDocumentoNota);

            int totalNota;
            int netoNota;
            int ivaNota;
            int subTotalNota;
            int descuentoNota;

            if (codRef == 1)
            {
                totalNota = origen.Total;
                netoNota = origen.Neto;
                ivaNota = origen.Iva;
                subTotalNota = origen.SubTotal;
                descuentoNota = origen.Descuento;

                origen.Estado = "Anulado";

                var cxcAbierta = await _db.CuentasPorCobrar
                    .Where(c => c.VentaID == origen.VentaID && (c.Estado == "Pendiente" || c.Estado == "Parcial"))
                    .ToListAsync();
                foreach (var cxc in cxcAbierta)
                {
                    cxc.Estado = "Anulada";
                    cxc.SaldoPendiente = 0;
                    cxc.Observacion = "Anulada por Nota de Crédito (CodRef 1)";
                }

                if (tipoDocumentoNota == 61 && devolverStock && origen.Detalles.Count > 0)
                {
                    var ids = origen.Detalles.Select(d => d.ProductoID).Distinct().ToList();
                    var productos = await _db.Productos
                        .Where(p => ids.Contains(p.ProductoID))
                        .ToDictionaryAsync(p => p.ProductoID);

                    foreach (var det in origen.Detalles)
                    {
                        if (productos.TryGetValue(det.ProductoID, out var prod) && prod.ControlarStock)
                            prod.Stock += det.Cantidad;
                    }
                }
            }
            else if (codRef == 2)
            {
                totalNota = 0;
                netoNota = 0;
                ivaNota = 0;
                subTotalNota = 0;
                descuentoNota = 0;
            }
            else
            {
                if (tipoDocumentoNota == 61 && itemsDevolucion is { Count: > 0 })
                {
                    foreach (var item in itemsDevolucion)
                    {
                        int comprado = origen.Detalles
                            .Where(d => d.ProductoID == item.ProductoID)
                            .Sum(d => d.Cantidad);
                        int devueltoAntes = yaDevueltas.GetValueOrDefault(item.ProductoID, 0);
                        int maxPermitido = Math.Max(0, comprado - devueltoAntes);
                        if (item.CantidadDevolver <= 0 || item.CantidadDevolver > maxPermitido)
                            throw new InvalidOperationException($"Cantidad inválida para {item.NombreProducto}. Disponible para devolver: {maxPermitido}.");
                    }

                    int sumaItems = itemsDevolucion.Sum(i => i.SubTotal);
                    if (sumaItems <= 0 || sumaItems > saldoDisponibleNc)
                        throw new InvalidOperationException($"El monto devuelto debe ser mayor a $0 y no superar el saldo disponible ({saldoDisponibleNc:N0}).");

                    totalNota = sumaItems;
                    netoNota = (int)Math.Round(totalNota / 1.19m, MidpointRounding.AwayFromZero);
                    ivaNota = totalNota - netoNota;
                    subTotalNota = totalNota;
                    descuentoNota = 0;

                    if (devolverStock)
                    {
                        var ids = itemsDevolucion.Select(d => d.ProductoID).Distinct().ToList();
                        var productos = await _db.Productos
                            .Where(p => ids.Contains(p.ProductoID))
                            .ToDictionaryAsync(p => p.ProductoID);

                        foreach (var item in itemsDevolucion)
                        {
                            if (productos.TryGetValue(item.ProductoID, out var prod) && prod.ControlarStock)
                                prod.Stock += item.CantidadDevolver;
                        }
                    }
                }
                else
                {
                    if (montoCorreccionBruto <= 0)
                        throw new InvalidOperationException("El monto de corrección debe ser mayor a $0.");

                    if (tipoDocumentoNota == 61 && montoCorreccionBruto > saldoDisponibleNc)
                        throw new InvalidOperationException($"El monto de la Nota de Crédito no puede superar el saldo disponible ({saldoDisponibleNc:N0}).");

                    totalNota = montoCorreccionBruto;
                    netoNota = (int)Math.Round(totalNota / 1.19m, MidpointRounding.AwayFromZero);
                    ivaNota = totalNota - netoNota;
                    subTotalNota = totalNota;
                    descuentoNota = 0;
                }
            }

            string nombreDoc = tipoDocumentoNota == 56
                ? "Nota de Débito Electrónica"
                : "Nota de Crédito Electrónica";

            var nota = new Venta
            {
                CajaTurnoID = origen.CajaTurnoID,
                NroTicket = 0,
                FechaTicket = DateTime.Now,
                TipoDocumento = tipoDocumentoNota,
                Documento = nombreDoc,
                NroDTE = folioNota,
                FecDoc = DateTime.Now,
                SubTotal = subTotalNota,
                Descuento = descuentoNota,
                Neto = netoNota,
                Iva = ivaNota,
                Total = totalNota,
                UsuarioOperador = string.IsNullOrWhiteSpace(usuarioOperador) ? origen.UsuarioOperador : usuarioOperador.Trim(),
                Vendedor = origen.Vendedor,
                ClienteNombre = origen.ClienteNombre,
                ClienteRut = origen.ClienteRut,
                Estado = "Emitido",
                MedioPago = tipoDocumentoNota == 56 ? "Nota de Débito" : "Nota de Crédito",
                Vuelto = 0,
                VentaReferenciaID = origen.VentaID,
                DocReferenciaTipo = origen.TipoDocumento,
                DocReferenciaFolio = origen.NroDTE,
                CodRef = codRef,
                RazonRef = razonRef.Trim()
            };

            if (codRef == 1)
            {
                foreach (var det in origen.Detalles)
                {
                    nota.Detalles.Add(new VentaDetalle
                    {
                        ProductoID = det.ProductoID,
                        NombreProducto = det.NombreProducto,
                        Cantidad = det.Cantidad,
                        PrecioUnitario = det.PrecioUnitario,
                        SubTotal = det.SubTotal,
                        Unidad = det.Unidad
                    });
                }
            }
            else if (codRef == 3 && tipoDocumentoNota == 61 && itemsDevolucion is { Count: > 0 })
            {
                foreach (var item in itemsDevolucion)
                {
                    nota.Detalles.Add(new VentaDetalle
                    {
                        ProductoID = item.ProductoID,
                        NombreProducto = item.NombreProducto,
                        Cantidad = item.CantidadDevolver,
                        PrecioUnitario = item.PrecioUnitario,
                        SubTotal = item.SubTotal,
                        Unidad = item.Unidad
                    });
                }
            }

            _db.Ventas.Add(nota);
            await _db.SaveChangesAsync();
            await tr.CommitAsync();
            return nota;
        }
        catch
        {
            await tr.RollbackAsync();
            throw;
        }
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

    public async Task ActualizarClienteVentaAsync(int ventaId, int? clienteId, string clienteNombre, string clienteRut)
    {
        var venta = await _db.Ventas.FirstOrDefaultAsync(v => v.VentaID == ventaId);
        if (venta is null)
            return;

        venta.ClienteID = clienteId;
        venta.ClienteNombre = string.IsNullOrWhiteSpace(clienteNombre) ? "Consumidor Final" : clienteNombre.Trim();
        venta.ClienteRut = (clienteRut ?? string.Empty).Trim();
        await _db.SaveChangesAsync();
    }

    public async Task DescartarVentaEnEsperaAsync(int ventaId)
    {
        var venta = await _db.Ventas.FirstOrDefaultAsync(v => v.VentaID == ventaId);
        if (venta is null)
            return;

        if (venta.Estado is "EnEspera" or "EnUso")
        {
            venta.Estado = "Anulado";

            var pedidoAsociado = await _db.Pedidos.FirstOrDefaultAsync(p => p.VentaID == venta.VentaID);
            if (pedidoAsociado is not null)
                pedidoAsociado.Estado = "Cancelado";

            await _db.SaveChangesAsync();
        }
    }

    private static string NormalizarMedioPago(string? raw)
    {
        string limpio = (raw ?? string.Empty).Trim();
        if (limpio.Contains("EFECTIVO", StringComparison.OrdinalIgnoreCase))
            return "Efectivo";
        if (limpio.Contains("DÉBITO", StringComparison.OrdinalIgnoreCase) || limpio.Contains("DEBITO", StringComparison.OrdinalIgnoreCase))
            return "Débito";
        if (limpio.Contains("PLAZO", StringComparison.OrdinalIgnoreCase) || limpio.Contains("COMERCIAL", StringComparison.OrdinalIgnoreCase))
            return "A Plazo";
        if (limpio.Contains("CRÉDITO", StringComparison.OrdinalIgnoreCase) || limpio.Contains("CREDITO", StringComparison.OrdinalIgnoreCase))
            return "Crédito";
        if (limpio.Contains("TRANSFER", StringComparison.OrdinalIgnoreCase))
            return "Transferencia";
        if (limpio.Contains("MÚLTIPLE", StringComparison.OrdinalIgnoreCase) || limpio.Contains("MULTIPLE", StringComparison.OrdinalIgnoreCase))
            return "Múltiple";
        return string.IsNullOrWhiteSpace(limpio) ? "Efectivo" : limpio;
    }
}
