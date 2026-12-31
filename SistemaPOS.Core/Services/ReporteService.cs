using Microsoft.EntityFrameworkCore;
using SistemaPOS.Core.Data;

namespace SistemaPOS.Core.Services;

public sealed record DesgloseMedioPagoReport(
    string MedioPago,
    int Cantidad,
    int Total,
    double Porcentaje);

public sealed record TopProductoReport(
    int ProductoID,
    string Nombre,
    int CantidadVendida,
    bool EsPesable,
    int TotalVentas,
    int GananciaNetaEstimada);

public sealed record TopVendedorReport(
    string Vendedor,
    int CantidadVentas,
    int TotalVentas);

public sealed record AlertaStockReport(
    int ProductoID,
    string Nombre,
    int Stock,
    bool EsPesable);

public sealed record VentaCategoriaReport(
    string Categoria,
    int Unidades,
    int TotalVentas,
    int GananciaNetaEstimada);

public sealed record AlertaVencimientoReport(
    int ProductoID,
    string Nombre,
    DateTime FechaVencimiento,
    int DiasRestantes,
    int Stock);

public sealed record DeudorCarteraReport(
    string ClienteNombre,
    int SaldoPendiente,
    int SaldoVencido,
    int CuentasAbiertas);

public sealed record ComparativaMensualReport(
    string NombreMesActual,
    string NombreMesAnterior,
    int VentasActual,
    int VentasAnterior,
    int CantidadActual,
    int CantidadAnterior,
    int ComprasActual,
    int ComprasAnterior,
    int GastosActual,
    int GastosAnterior);

public sealed record ReporteGeneralResult(
    int CantidadVentas,
    int VentasBrutas,
    int VentasNetas,
    int VentasPeriodoAnterior,
    int TicketPromedio,
    int CostoNetoVendido,
    int GananciaNetaProductos,
    int ComprasMercaderia,
    int GastosInternos,
    int UtilidadOperacionalEstimada,
    int IvaDebitoVentas,
    int IvaCreditoCompras,
    int IvaEstimadoAPagar,
    int CantidadNotasCredito,
    int TotalNotasCredito,
    int SaldoTotalPorCobrar,
    int SaldoVencidoPorCobrar,
    int AbonosCxcPeriodo,
    int PedidosActivosCount,
    int SaldoComprometidoPedidos,
    int AbonosPedidosPeriodo,
    ComparativaMensualReport ComparativaMensual,
    List<DesgloseMedioPagoReport> PorMedioPago,
    List<TopProductoReport> TopProductos,
    List<TopVendedorReport> TopVendedores,
    List<AlertaStockReport> AlertasStock,
    List<VentaCategoriaReport> PorCategoria,
    List<AlertaVencimientoReport> AlertasVencimiento,
    List<DeudorCarteraReport> TopDeudores);

public sealed class ReporteService
{
    private readonly AppDbContext _db;

    public ReporteService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<ReporteGeneralResult> ObtenerReporteGeneralAsync(DateTime fechaDesde, DateTime fechaHasta)
    {
        DateTime inicio = fechaDesde.Date;
        DateTime fin = fechaHasta.Date.AddDays(1);

        int dias = Math.Max(1, (int)(fin - inicio).TotalDays);
        DateTime inicioAnterior = inicio.AddDays(-dias);
        DateTime finAnterior = inicio;

        var ventasPeriodo = await _db.Ventas
            .AsNoTracking()
            .Where(v => v.FecDoc >= inicio && v.FecDoc < fin && v.Estado == "Emitido")
            .ToListAsync();

        var ventasPrevias = await _db.Ventas
            .AsNoTracking()
            .Where(v => v.FecDoc >= inicioAnterior && v.FecDoc < finAnterior && v.Estado == "Emitido")
            .ToListAsync();

        int ventasBrutas = CalcularVentasTotales(ventasPeriodo, soloNeto: false);
        int ventasNetas = CalcularVentasTotales(ventasPeriodo, soloNeto: true);
        int ventasPreviasBrutas = CalcularVentasTotales(ventasPrevias, soloNeto: false);

        var ventasComerciales = ventasPeriodo
            .Where(v => v.DocReferenciaTipo != 900 && v.TipoDocumento is 39 or 33 or 0)
            .ToList();
        int cantidadVentas = ventasComerciales.Count;
        int ticketPromedio = cantidadVentas > 0 ? ventasBrutas / cantidadVentas : 0;

        // IVA Débito (ventas + ND - NC) y Notas de Crédito del período
        int ivaDebitoVentas = ventasPeriodo
            .Where(v => v.DocReferenciaTipo != 900 && (v.TipoDocumento is 39 or 33 || (v.TipoDocumento == 56 && v.CodRef is 1 or 3)))
            .Sum(v => v.Iva)
            - ventasPeriodo
            .Where(v => v.TipoDocumento == 61)
            .Sum(v => v.Iva);

        var notasCreditoPeriodo = ventasPeriodo
            .Where(v => v.TipoDocumento == 61)
            .ToList();
        int cantidadNotasCredito = notasCreditoPeriodo.Count;
        int totalNotasCredito = notasCreditoPeriodo.Sum(v => v.Total);

        // Costo y ganancia neta por detalle vendido en el período
        var ventaIds = ventasComerciales.Select(v => v.VentaID).ToList();
        var detalles = ventaIds.Count > 0
            ? await _db.VentaDetalles
                .AsNoTracking()
                .Where(d => ventaIds.Contains(d.VentaID))
                .ToListAsync()
            : [];

        var productos = await _db.Productos
            .AsNoTracking()
            .Where(p => p.Estado)
            .ToListAsync();

        var mapaProd = productos.ToDictionary(p => p.ProductoID);

        int costoNetoVendido = 0;
        foreach (var det in detalles)
        {
            if (mapaProd.TryGetValue(det.ProductoID, out var prod))
                costoNetoVendido += (int)Math.Round(prod.PrecioCosto * det.Cantidad, MidpointRounding.AwayFromZero);
        }

        int gananciaNetaProductos = ventasNetas - costoNetoVendido;

        // Compras y gastos del período
        var comprasPeriodo = await _db.Compras
            .AsNoTracking()
            .Where(c => c.Fecha >= inicio && c.Fecha < fin && c.Estado == "Recibida")
            .ToListAsync();

        int comprasMercaderia = comprasPeriodo.Where(c => c.TipoCompra == "Mercaderia").Sum(c => c.Total);
        int gastosInternos = comprasPeriodo.Where(c => c.TipoCompra == "Gasto").Sum(c => c.Total);
        int gastosInternosNetos = comprasPeriodo.Where(c => c.TipoCompra == "Gasto").Sum(c => c.Neto);
        int ivaCreditoCompras = comprasPeriodo.Where(c => c.TipoDocumento is 33 or 56).Sum(c => c.Iva)
            - comprasPeriodo.Where(c => c.TipoDocumento == 61).Sum(c => c.Iva);
        int ivaEstimadoAPagar = ivaDebitoVentas - ivaCreditoCompras;
        int utilidadOperacional = gananciaNetaProductos - gastosInternosNetos;

        // Comparativa Mes Actual vs Mes Anterior
        DateTime mesActualInicio = new(DateTime.Today.Year, DateTime.Today.Month, 1);
        DateTime mesActualFin = mesActualInicio.AddMonths(1);
        DateTime mesAntInicio = mesActualInicio.AddMonths(-1);
        DateTime mesAntFin = mesActualInicio;

        var ventasMesAct = await _db.Ventas
            .AsNoTracking()
            .Where(v => v.FecDoc >= mesActualInicio && v.FecDoc < mesActualFin && v.Estado == "Emitido")
            .ToListAsync();

        var ventasMesAnt = await _db.Ventas
            .AsNoTracking()
            .Where(v => v.FecDoc >= mesAntInicio && v.FecDoc < mesAntFin && v.Estado == "Emitido")
            .ToListAsync();

        var comprasMesAct = await _db.Compras
            .AsNoTracking()
            .Where(c => c.Fecha >= mesActualInicio && c.Fecha < mesActualFin && c.Estado == "Recibida")
            .ToListAsync();

        var comprasMesAnt = await _db.Compras
            .AsNoTracking()
            .Where(c => c.Fecha >= mesAntInicio && c.Fecha < mesAntFin && c.Estado == "Recibida")
            .ToListAsync();

        var comparativa = new ComparativaMensualReport(
            mesActualInicio.ToString("MMM yyyy"),
            mesAntInicio.ToString("MMM yyyy"),
            CalcularVentasTotales(ventasMesAct, soloNeto: false),
            CalcularVentasTotales(ventasMesAnt, soloNeto: false),
            ventasMesAct.Count(v => v.TipoDocumento is 39 or 33 or 0),
            ventasMesAnt.Count(v => v.TipoDocumento is 39 or 33 or 0),
            comprasMesAct.Where(c => c.TipoCompra == "Mercaderia").Sum(c => c.Total),
            comprasMesAnt.Where(c => c.TipoCompra == "Mercaderia").Sum(c => c.Total),
            comprasMesAct.Where(c => c.TipoCompra == "Gasto").Sum(c => c.Total),
            comprasMesAnt.Where(c => c.TipoCompra == "Gasto").Sum(c => c.Total));

        // Desglose por medio de pago (normalizado)
        int totalMedios = Math.Max(1, ventasComerciales.Sum(v => v.Total));
        var porMedioPago = ventasComerciales
            .GroupBy(v => NormalizarMedioPagoReporte(v.MedioPago))
            .Select(g => new DesgloseMedioPagoReport(
                g.Key,
                g.Count(),
                g.Sum(x => x.Total),
                Math.Round((double)g.Sum(x => x.Total) / totalMedios, 4)))
            .OrderByDescending(x => x.Total)
            .ToList();

        // Top 8 productos más vendidos
        var topProductos = detalles
            .GroupBy(d => d.ProductoID)
            .Select(g =>
            {
                mapaProd.TryGetValue(g.Key, out var prod);
                int totalBruto = g.Sum(x => x.SubTotal);
                int totalNeto = (int)Math.Round(totalBruto / 1.19m, MidpointRounding.AwayFromZero);
                int cant = g.Sum(x => x.Cantidad);
                int costo = prod is not null
                    ? (int)Math.Round(prod.PrecioCosto * cant, MidpointRounding.AwayFromZero)
                    : 0;
                return new TopProductoReport(
                    g.Key,
                    g.First().NombreProducto,
                    cant,
                    prod?.EsPesable ?? false,
                    totalBruto,
                    totalNeto - costo);
            })
            .OrderByDescending(x => x.TotalVentas)
            .Take(8)
            .ToList();

        // Top 5 vendedores
        var topVendedores = ventasComerciales
            .GroupBy(v => string.IsNullOrWhiteSpace(v.Vendedor) ? v.UsuarioOperador : v.Vendedor)
            .Select(g => new TopVendedorReport(
                g.Key,
                g.Count(),
                g.Sum(x => x.Total)))
            .OrderByDescending(x => x.TotalVentas)
            .Take(5)
            .ToList();

        // Alertas de stock bajo (respeta ControlarStock y StockMinimo por producto)
        var alertasStock = productos
            .Where(p => p.ControlarStock && (
                (!p.EsPesable && p.Stock <= (p.StockMinimo > 0 ? p.StockMinimo : 5)) ||
                (p.EsPesable && p.Stock <= (p.StockMinimo > 0 ? p.StockMinimo : 1000))))
            .OrderBy(p => p.Stock)
            .Take(10)
            .Select(p => new AlertaStockReport(p.ProductoID, p.Nombre, p.Stock, p.EsPesable))
            .ToList();

        // Ventas por categoría
        var porCategoria = detalles
            .GroupBy(d =>
            {
                if (mapaProd.TryGetValue(d.ProductoID, out var prod) && !string.IsNullOrWhiteSpace(prod.Categoria))
                    return prod.Categoria.Trim();
                return "General";
            }, StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                int bruto = g.Sum(x => x.SubTotal);
                int neto = (int)Math.Round(bruto / 1.19m, MidpointRounding.AwayFromZero);
                int costo = g.Sum(x => mapaProd.TryGetValue(x.ProductoID, out var p)
                    ? (int)Math.Round(p.PrecioCosto * x.Cantidad, MidpointRounding.AwayFromZero)
                    : 0);
                return new VentaCategoriaReport(
                    g.First().ProductoID > 0 && mapaProd.TryGetValue(g.First().ProductoID, out var pCat) && !string.IsNullOrWhiteSpace(pCat.Categoria)
                        ? pCat.Categoria.Trim()
                        : g.Key,
                    g.Sum(x => x.Cantidad),
                    bruto,
                    neto - costo);
            })
            .OrderByDescending(x => x.TotalVentas)
            .Take(10)
            .ToList();

        // Alertas de productos próximos a vencer (próximos 30 días o ya vencidos)
        DateTime limiteVenc = DateTime.Today.AddDays(30);
        var alertasVencimiento = productos
            .Where(p => p.FechaVencimiento.HasValue && p.FechaVencimiento.Value.Date <= limiteVenc && (!p.ControlarStock || p.Stock > 0))
            .OrderBy(p => p.FechaVencimiento!.Value)
            .Take(12)
            .Select(p => new AlertaVencimientoReport(
                p.ProductoID,
                p.Nombre,
                p.FechaVencimiento!.Value,
                (int)(p.FechaVencimiento.Value.Date - DateTime.Today).TotalDays,
                p.Stock))
            .ToList();

        // Cuentas por cobrar y abonos del período
        var cuentasAbiertas = await _db.CuentasPorCobrar
            .AsNoTracking()
            .Where(c => c.Estado == "Pendiente" || c.Estado == "Parcial")
            .ToListAsync();

        var clienteIdsCxc = cuentasAbiertas.Select(c => c.ClienteID).Distinct().ToList();
        var clientesMap = clienteIdsCxc.Count > 0
            ? await _db.Clientes
                .AsNoTracking()
                .Where(cl => clienteIdsCxc.Contains(cl.ClienteID))
                .ToDictionaryAsync(cl => cl.ClienteID, cl => cl.Nombre)
            : new Dictionary<int, string>();

        int saldoTotalPorCobrar = cuentasAbiertas.Sum(c => c.SaldoPendiente);
        int saldoVencidoPorCobrar = cuentasAbiertas
            .Where(c => c.FechaVencimiento.HasValue && c.FechaVencimiento.Value.Date < DateTime.Today)
            .Sum(c => c.SaldoPendiente);

        int abonosCxcPeriodo = await _db.AbonosCuentasPorCobrar
            .AsNoTracking()
            .Where(a => a.Fecha >= inicio && a.Fecha < fin)
            .SumAsync(a => (int?)a.Monto) ?? 0;

        var topDeudores = cuentasAbiertas
            .GroupBy(c => c.ClienteID)
            .Select(g => new DeudorCarteraReport(
                clientesMap.TryGetValue(g.Key, out var nom) ? nom : $"Cliente #{g.Key}",
                g.Sum(x => x.SaldoPendiente),
                g.Where(x => x.FechaVencimiento.HasValue && x.FechaVencimiento.Value.Date < DateTime.Today).Sum(x => x.SaldoPendiente),
                g.Count()))
            .OrderByDescending(d => d.SaldoVencido)
            .ThenByDescending(d => d.SaldoPendiente)
            .Take(8)
            .ToList();

        // Pedidos / Reservas activos y abonos recibidos en el período
        var pedidosActivos = await _db.Pedidos
            .AsNoTracking()
            .Where(p => p.Estado == "Pendiente" || p.Estado == "EnPreparacion" || p.Estado == "Listo" || p.Estado == "EnCaja")
            .ToListAsync();

        int pedidosActivosCount = pedidosActivos.Count;
        int saldoComprometidoPedidos = pedidosActivos.Sum(p => p.SaldoPendiente);
        int abonosPedidosPeriodo = ventasPeriodo
            .Where(v => v.DocReferenciaTipo == 900)
            .Sum(v => v.Total);

        return new ReporteGeneralResult(
            cantidadVentas,
            ventasBrutas,
            ventasNetas,
            ventasPreviasBrutas,
            ticketPromedio,
            costoNetoVendido,
            gananciaNetaProductos,
            comprasMercaderia,
            gastosInternos,
            utilidadOperacional,
            ivaDebitoVentas,
            ivaCreditoCompras,
            ivaEstimadoAPagar,
            cantidadNotasCredito,
            totalNotasCredito,
            saldoTotalPorCobrar,
            saldoVencidoPorCobrar,
            abonosCxcPeriodo,
            pedidosActivosCount,
            saldoComprometidoPedidos,
            abonosPedidosPeriodo,
            comparativa,
            porMedioPago,
            topProductos,
            topVendedores,
            alertasStock,
            porCategoria,
            alertasVencimiento,
            topDeudores);
    }

    private static string NormalizarMedioPagoReporte(string? medio)
    {
        string m = (medio ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(m))
            return "Efectivo";

        if (m.Contains("EFECTIVO", StringComparison.OrdinalIgnoreCase))
            return "Efectivo";
        if (m.Contains("DÉBITO", StringComparison.OrdinalIgnoreCase) || m.Contains("DEBITO", StringComparison.OrdinalIgnoreCase))
            return "Débito";
        if (m.Contains("CRÉDITO COMERCIAL", StringComparison.OrdinalIgnoreCase) ||
            m.Contains("CREDITO COMERCIAL", StringComparison.OrdinalIgnoreCase) ||
            m.Contains("PLAZO", StringComparison.OrdinalIgnoreCase))
            return "A Plazo";
        if (m.Contains("CRÉDITO", StringComparison.OrdinalIgnoreCase) || m.Contains("CREDITO", StringComparison.OrdinalIgnoreCase))
            return "Crédito";
        if (m.Contains("TRANSFERENCIA", StringComparison.OrdinalIgnoreCase))
            return "Transferencia";
        if (m.Contains("MÚLTIPLE", StringComparison.OrdinalIgnoreCase) || m.Contains("MULTIPLE", StringComparison.OrdinalIgnoreCase))
            return "Múltiple";

        return m;
    }

    private static int CalcularVentasTotales(List<Models.Venta> ventas, bool soloNeto)
    {
        int positivos = ventas
            .Where(v => v.TipoDocumento is 39 or 33 or 0 || (v.TipoDocumento == 56 && v.CodRef is 1 or 3))
            .Sum(v => soloNeto ? v.Neto : v.Total);

        int ncParciales = ventas
            .Where(v => v.TipoDocumento == 61 && v.CodRef == 3)
            .Sum(v => soloNeto ? v.Neto : v.Total);

        return positivos - ncParciales;
    }
}
