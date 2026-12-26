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
    ComparativaMensualReport ComparativaMensual,
    List<DesgloseMedioPagoReport> PorMedioPago,
    List<TopProductoReport> TopProductos,
    List<TopVendedorReport> TopVendedores,
    List<AlertaStockReport> AlertasStock);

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
            .Where(v => v.TipoDocumento is 39 or 33 or 0)
            .ToList();
        int cantidadVentas = ventasComerciales.Count;
        int ticketPromedio = cantidadVentas > 0 ? ventasBrutas / cantidadVentas : 0;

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

        // Desglose por medio de pago
        int totalMedios = Math.Max(1, ventasComerciales.Sum(v => v.Total));
        var porMedioPago = ventasComerciales
            .GroupBy(v => string.IsNullOrWhiteSpace(v.MedioPago) ? "Efectivo" : v.MedioPago)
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

        // Alertas de stock bajo
        var alertasStock = productos
            .Where(p => (!p.EsPesable && p.Stock <= 5) || (p.EsPesable && p.Stock <= 1000))
            .OrderBy(p => p.Stock)
            .Take(10)
            .Select(p => new AlertaStockReport(p.ProductoID, p.Nombre, p.Stock, p.EsPesable))
            .ToList();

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
            comparativa,
            porMedioPago,
            topProductos,
            topVendedores,
            alertasStock);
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
