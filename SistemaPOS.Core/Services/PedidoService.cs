using Microsoft.EntityFrameworkCore;
using SistemaPOS.Core.Data;
using SistemaPOS.Core.Helpers;
using SistemaPOS.Core.Models;

namespace SistemaPOS.Core.Services;

public sealed record KpisPedidos(
    int Activos,
    int ParaHoy,
    int ConDespacho,
    int TotalComprometido);

public sealed class PedidoService
{
    private readonly AppDbContext _db;

    public PedidoService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<KpisPedidos> ObtenerKpisAsync()
    {
        var activos = await _db.Pedidos
            .AsNoTracking()
            .Where(p => p.Estado == "Pendiente" || p.Estado == "EnPreparacion" || p.Estado == "Listo")
            .ToListAsync();

        DateTime hoy = DateTime.Today;
        DateTime manana = hoy.AddDays(1);

        return new KpisPedidos(
            Activos: activos.Count,
            ParaHoy: activos.Count(p => p.FechaEntrega >= hoy && p.FechaEntrega < manana),
            ConDespacho: activos.Count(p => p.RequiereDespacho),
            TotalComprometido: activos.Sum(p => p.SaldoPendiente));
    }

    public async Task<List<Pedido>> ObtenerPedidosAsync(string? filtroEstado = null, string? busqueda = null, int? limite = null)
    {
        var query = _db.Pedidos
            .AsNoTracking()
            .Include(p => p.Detalles)
            .AsQueryable();

        if (string.Equals(filtroEstado, "Activos", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(p => p.Estado == "Pendiente" || p.Estado == "EnPreparacion" || p.Estado == "Listo" || p.Estado == "EnCaja");
        }
        else if (!string.IsNullOrWhiteSpace(filtroEstado) &&
                 !string.Equals(filtroEstado, "Todos", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(p => p.Estado == filtroEstado);
        }

        var ordenada = query
            .OrderBy(p => p.Estado == "Cancelado" || p.Estado == "Facturado" || p.Estado == "Pagado" || p.Estado == "Despachado")
            .ThenBy(p => p.FechaEntrega)
            .ThenByDescending(p => p.PedidoID);

        var lista = string.IsNullOrWhiteSpace(busqueda) && limite is > 0
            ? await ordenada.Take(limite.Value).ToListAsync()
            : await ordenada.ToListAsync();

        if (!string.IsNullOrWhiteSpace(busqueda))
        {
            string f = busqueda.Trim();
            string fRut = RutHelper.Limpiar(f);
            lista = lista.Where(p =>
                BuscadorHelper.CoincidePorInicioDePalabra(f, p.ClienteNombre, p.DireccionDespacho, p.NroPedido.ToString()) ||
                (!string.IsNullOrWhiteSpace(fRut) &&
                 RutHelper.Limpiar(p.ClienteRut).Contains(fRut, StringComparison.OrdinalIgnoreCase))
            ).ToList();

            if (limite is > 0 && lista.Count > limite.Value)
                lista = lista.Take(limite.Value).ToList();
        }

        return lista;
    }

    public async Task<Pedido> CrearPedidoAsync(
        IReadOnlyCollection<ItemCarritoVenta> carrito,
        string vendedor,
        string usuarioOperador,
        int? clienteId,
        string clienteNombre,
        string clienteRut,
        DateTime fechaEntrega,
        bool requiereDespacho,
        string direccionDespacho,
        string telefonoContacto,
        int abono,
        string observacion)
    {
        if (carrito.Count == 0)
            throw new InvalidOperationException("El carrito no puede estar vacío.");

        int total = carrito.Sum(i => i.Subtotal);

        await using var tr = await _db.Database.BeginTransactionAsync();
        try
        {
            int ultimoNro = await _db.Pedidos
                .OrderByDescending(p => p.PedidoID)
                .Select(p => (int?)p.NroPedido)
                .FirstOrDefaultAsync() ?? 0;

            // El abono solo se suma cuando Caja realmente cobra el ticket de abono.
            var pedido = new Pedido
            {
                NroPedido = ultimoNro + 1,
                FechaCreacion = DateTime.Now,
                FechaEntrega = fechaEntrega,
                ClienteID = clienteId,
                ClienteNombre = string.IsNullOrWhiteSpace(clienteNombre) ? "Consumidor Final" : clienteNombre.Trim(),
                ClienteRut = (clienteRut ?? string.Empty).Trim(),
                DireccionDespacho = (direccionDespacho ?? string.Empty).Trim(),
                TelefonoContacto = (telefonoContacto ?? string.Empty).Trim(),
                Vendedor = string.IsNullOrWhiteSpace(vendedor) ? "Vendedor" : vendedor.Trim(),
                UsuarioOperador = string.IsNullOrWhiteSpace(usuarioOperador) ? vendedor : usuarioOperador.Trim(),
                Total = total,
                Abono = 0,
                SaldoPendiente = total,
                RequiereDespacho = requiereDespacho,
                Estado = "Pendiente",
                Observacion = (observacion ?? string.Empty).Trim()
            };

            _db.Pedidos.Add(pedido);
            await _db.SaveChangesAsync();

            foreach (var item in carrito)
            {
                var prod = await _db.Productos.FirstOrDefaultAsync(p => p.ProductoID == item.ProductoID);
                if (prod is null || !prod.Estado)
                    throw new InvalidOperationException($"El producto '{item.Nombre}' ya no está disponible.");

                if (prod.ControlarStock)
                {
                    if (prod.Stock < item.Cantidad)
                        throw new InvalidOperationException($"Stock insuficiente para reservar '{prod.Nombre}'. Disponible: {prod.Stock}.");

                    prod.Stock -= item.Cantidad;
                }

                _db.PedidoDetalles.Add(new PedidoDetalle
                {
                    PedidoID = pedido.PedidoID,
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
            return pedido;
        }
        catch
        {
            await tr.RollbackAsync();
            throw;
        }
    }

    public async Task CambiarEstadoAsync(int pedidoId, string nuevoEstado)
    {
        await using var tr = await _db.Database.BeginTransactionAsync();
        try
        {
            var pedido = await _db.Pedidos
                .Include(p => p.Detalles)
                .FirstOrDefaultAsync(p => p.PedidoID == pedidoId);
            if (pedido is null)
                throw new InvalidOperationException("El pedido ya no existe.");

            if (string.Equals(nuevoEstado, "Cancelado", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(pedido.Estado, "Cancelado", StringComparison.OrdinalIgnoreCase))
            {
                if (pedido.VentaID is > 0)
                    throw new InvalidOperationException("Este pedido ya fue enviado a Caja/Facturado; anúlalo desde Caja o Libro de Ventas.");

                var ids = pedido.Detalles.Select(d => d.ProductoID).Distinct().ToList();
                var productos = await _db.Productos
                    .Where(p => ids.Contains(p.ProductoID))
                    .ToDictionaryAsync(p => p.ProductoID);

                foreach (var det in pedido.Detalles)
                {
                    if (productos.TryGetValue(det.ProductoID, out var prod) && prod.ControlarStock)
                        prod.Stock += det.Cantidad;
                }
            }

            pedido.Estado = nuevoEstado;
            await _db.SaveChangesAsync();
            await tr.CommitAsync();
        }
        catch
        {
            await tr.RollbackAsync();
            throw;
        }
    }

    public async Task<Venta> EnviarACajaAsync(int pedidoId, string usuarioOperador)
    {
        await using var tr = await _db.Database.BeginTransactionAsync();
        try
        {
            var pedido = await _db.Pedidos
                .Include(p => p.Detalles)
                .FirstOrDefaultAsync(p => p.PedidoID == pedidoId);
            if (pedido is null)
                throw new InvalidOperationException("El pedido ya no existe.");

            if (pedido.Estado == "Cancelado")
                throw new InvalidOperationException("No se puede enviar a Caja un pedido cancelado.");

            if (pedido.VentaID is > 0)
            {
                var ventaExistente = await _db.Ventas.FirstOrDefaultAsync(v => v.VentaID == pedido.VentaID.Value);
                if (ventaExistente is not null)
                    return ventaExistente;
            }

            int ultimoTicket = await _db.Ventas
                .Where(v => v.NroTicket > 0)
                .OrderByDescending(v => v.VentaID)
                .Select(v => (int?)v.NroTicket)
                .FirstOrDefaultAsync() ?? 0;

            int nroTicket = ultimoTicket >= 999999 ? 1 : ultimoTicket + 1;
            int total = pedido.SaldoPendiente > 0 ? pedido.SaldoPendiente : pedido.Total;
            int neto = (int)Math.Round(total / 1.19m, MidpointRounding.AwayFromZero);

            var venta = new Venta
            {
                NroTicket = nroTicket,
                FechaTicket = DateTime.Now,
                TipoDocumento = 0,
                Documento = "Ticket de Atención",
                NroDTE = nroTicket,
                FecDoc = DateTime.Now,
                SubTotal = pedido.Total,
                Descuento = pedido.Abono,
                Neto = neto,
                Iva = total - neto,
                Total = total,
                UsuarioOperador = string.IsNullOrWhiteSpace(usuarioOperador) ? pedido.UsuarioOperador : usuarioOperador.Trim(),
                Vendedor = pedido.Vendedor,
                ClienteID = pedido.ClienteID,
                ClienteNombre = pedido.ClienteNombre,
                ClienteRut = pedido.ClienteRut,
                Estado = "Pendiente",
                MedioPago = "Efectivo",
                Vuelto = 0
            };

            _db.Ventas.Add(venta);
            await _db.SaveChangesAsync();

            foreach (var det in pedido.Detalles)
            {
                _db.VentaDetalles.Add(new VentaDetalle
                {
                    VentaID = venta.VentaID,
                    ProductoID = det.ProductoID,
                    NombreProducto = det.NombreProducto,
                    Cantidad = det.Cantidad,
                    PrecioUnitario = det.PrecioUnitario,
                    SubTotal = det.SubTotal,
                    Unidad = det.Unidad
                });
            }

            pedido.VentaID = venta.VentaID;
            pedido.Estado = "EnCaja";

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

    public async Task<Venta> EnviarAbonoACajaAsync(int pedidoId, int montoAbono, string usuarioOperador)
    {
        if (montoAbono <= 0)
            throw new InvalidOperationException("El monto del abono debe ser mayor a $ 0.");

        await using var tr = await _db.Database.BeginTransactionAsync();
        try
        {
            var pedido = await _db.Pedidos
                .Include(p => p.Detalles)
                .FirstOrDefaultAsync(p => p.PedidoID == pedidoId);
            if (pedido is null)
                throw new InvalidOperationException("El pedido ya no existe.");

            if (pedido.Estado is "Cancelado" or "Facturado" or "Pagado" or "Despachado")
                throw new InvalidOperationException($"No se puede abonar a un pedido en estado {pedido.Estado}.");

            if (montoAbono > pedido.SaldoPendiente)
                throw new InvalidOperationException($"El abono ({MonedaHelper.Formatear(montoAbono, conSigno: true)}) supera el saldo pendiente ({MonedaHelper.Formatear(pedido.SaldoPendiente, conSigno: true)}).");

            int ultimoTicket = await _db.Ventas
                .Where(v => v.NroTicket > 0)
                .OrderByDescending(v => v.VentaID)
                .Select(v => (int?)v.NroTicket)
                .FirstOrDefaultAsync() ?? 0;

            int nroTicket = ultimoTicket >= 999999 ? 1 : ultimoTicket + 1;
            int neto = (int)Math.Round(montoAbono / 1.19m, MidpointRounding.AwayFromZero);

            var ventaAbono = new Venta
            {
                NroTicket = nroTicket,
                FechaTicket = DateTime.Now,
                TipoDocumento = 0,
                Documento = $"Abono Reserva #{pedido.NroPedido:0000}",
                NroDTE = nroTicket,
                FecDoc = DateTime.Now,
                SubTotal = pedido.Total,
                Descuento = pedido.Abono,
                Neto = neto,
                Iva = montoAbono - neto,
                Total = montoAbono,
                UsuarioOperador = string.IsNullOrWhiteSpace(usuarioOperador) ? pedido.UsuarioOperador : usuarioOperador.Trim(),
                Vendedor = pedido.Vendedor,
                ClienteID = pedido.ClienteID,
                ClienteNombre = pedido.ClienteNombre,
                ClienteRut = pedido.ClienteRut,
                Estado = "Pendiente",
                MedioPago = "Efectivo",
                Vuelto = 0,
                VentaReferenciaID = pedido.PedidoID,
                DocReferenciaTipo = 900,
                DocReferenciaFolio = pedido.NroPedido,
                RazonRef = $"Abono reserva Pedido #{pedido.NroPedido:0000}"
            };

            _db.Ventas.Add(ventaAbono);
            await _db.SaveChangesAsync();

            foreach (var det in pedido.Detalles)
            {
                _db.VentaDetalles.Add(new VentaDetalle
                {
                    VentaID = ventaAbono.VentaID,
                    ProductoID = det.ProductoID,
                    NombreProducto = det.NombreProducto,
                    Cantidad = det.Cantidad,
                    PrecioUnitario = det.PrecioUnitario,
                    SubTotal = det.SubTotal,
                    Unidad = det.Unidad
                });
            }

            await _db.SaveChangesAsync();
            await tr.CommitAsync();
            return ventaAbono;
        }
        catch
        {
            await tr.RollbackAsync();
            throw;
        }
    }

    public async Task<(Venta Guia, List<VentaDetalle> Detalles)> EmitirGuiaDespachoAsync(
        int pedidoId,
        int? cajaTurnoId,
        string usuarioOperador)
    {
        await using var tr = await _db.Database.BeginTransactionAsync();
        try
        {
            var pedido = await _db.Pedidos
                .Include(p => p.Detalles)
                .FirstOrDefaultAsync(p => p.PedidoID == pedidoId);
            if (pedido is null)
                throw new InvalidOperationException("El pedido ya no existe.");

            if (pedido.Estado == "Cancelado")
                throw new InvalidOperationException("No se puede emitir Guía de Despacho de un pedido cancelado.");

            if (string.IsNullOrWhiteSpace(pedido.ClienteRut))
                throw new InvalidOperationException("La Guía de Despacho Electrónica (52) requiere un cliente con RUT.");

            var folioActivo = await _db.Folios
                .Where(f => f.TipoDocumento == 52 && f.Activo && f.UltimoUsado < f.Hasta)
                .OrderBy(f => f.Desde)
                .FirstOrDefaultAsync();

            int nroDte;
            if (folioActivo is not null)
            {
                nroDte = folioActivo.UltimoUsado < folioActivo.Desde ? folioActivo.Desde : folioActivo.UltimoUsado + 1;
                folioActivo.UltimoUsado = nroDte;
                if (folioActivo.UltimoUsado >= folioActivo.Hasta)
                    folioActivo.Activo = false;
            }
            else
            {
                int ultimoGuia = await _db.Ventas
                    .Where(v => v.TipoDocumento == 52)
                    .MaxAsync(v => (int?)v.NroDTE) ?? 0;
                nroDte = ultimoGuia + 1;
            }

            int total = pedido.Total;
            int neto = (int)Math.Round(total / 1.19m, MidpointRounding.AwayFromZero);

            var guia = new Venta
            {
                CajaTurnoID = cajaTurnoId,
                NroTicket = 0,
                FechaTicket = DateTime.Now,
                TipoDocumento = 52,
                Documento = "Guía de Despacho Electrónica",
                NroDTE = nroDte,
                FecDoc = DateTime.Now,
                SubTotal = total,
                Descuento = 0,
                Neto = neto,
                Iva = total - neto,
                Total = total,
                UsuarioOperador = string.IsNullOrWhiteSpace(usuarioOperador) ? pedido.UsuarioOperador : usuarioOperador.Trim(),
                Vendedor = pedido.Vendedor,
                ClienteID = pedido.ClienteID,
                ClienteNombre = pedido.ClienteNombre,
                ClienteRut = pedido.ClienteRut,
                Estado = "Emitido",
                MedioPago = "Guía Despacho",
                Vuelto = 0,
                RazonRef = string.IsNullOrWhiteSpace(pedido.DireccionDespacho)
                    ? $"Pedido #{pedido.NroPedido:0000}"
                    : $"Despacho: {pedido.DireccionDespacho}"
            };

            _db.Ventas.Add(guia);
            await _db.SaveChangesAsync();

            var detalles = new List<VentaDetalle>(pedido.Detalles.Count);
            foreach (var det in pedido.Detalles)
            {
                var vd = new VentaDetalle
                {
                    VentaID = guia.VentaID,
                    ProductoID = det.ProductoID,
                    NombreProducto = det.NombreProducto,
                    Cantidad = det.Cantidad,
                    PrecioUnitario = det.PrecioUnitario,
                    SubTotal = det.SubTotal,
                    Unidad = det.Unidad
                };
                detalles.Add(vd);
                _db.VentaDetalles.Add(vd);
            }

            pedido.VentaID = guia.VentaID;
            pedido.FechaEntrega = DateTime.Now;
            pedido.Estado = "Despachado";

            await _db.SaveChangesAsync();
            await tr.CommitAsync();
            return (guia, detalles);
        }
        catch
        {
            await tr.RollbackAsync();
            throw;
        }
    }

    public async Task<List<Venta>> ObtenerAbonosPedidoAsync(int pedidoId)
    {
        return await _db.Ventas
            .AsNoTracking()
            .Where(v => v.DocReferenciaTipo == 900 && v.VentaReferenciaID == pedidoId && v.Estado == "Emitido")
            .OrderBy(v => v.FecDoc)
            .ThenBy(v => v.VentaID)
            .ToListAsync();
    }
}
