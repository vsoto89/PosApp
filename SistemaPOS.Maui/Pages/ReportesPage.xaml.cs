using Microsoft.Extensions.DependencyInjection;
using SistemaPOS.Core.Helpers;
using SistemaPOS.Core.Models;
using SistemaPOS.Core.Services;

namespace SistemaPOS.Maui.Pages;

public sealed class MedioPagoReporteVm
{
    public required DesgloseMedioPagoReport Origen { get; init; }
    public string MedioPago => $"{Origen.MedioPago} ({Origen.Cantidad})";
    public double Porcentaje => Origen.Porcentaje;
    public string PorcentajeTexto => $"{Origen.Porcentaje * 100:0.0}%";
    public string TotalFormateado => MonedaHelper.Formatear(Origen.Total, conSigno: true);
}

public sealed class TopProductoReporteVm
{
    public required TopProductoReport Origen { get; init; }
    public string Nombre => Origen.Nombre;
    public string CantidadTexto => Origen.EsPesable
        ? $"{Origen.CantidadVendida / 1000.0:0.##} Kg vendidos"
        : $"{Origen.CantidadVendida} un. vendidas";
    public string GananciaTexto => $"Gan: {MonedaHelper.Formatear(Origen.GananciaNetaEstimada, conSigno: true)}";
    public string TotalFormateado => MonedaHelper.Formatear(Origen.TotalVentas, conSigno: true);
}

public sealed class TopVendedorReporteVm
{
    public required TopVendedorReport Origen { get; init; }
    public string Vendedor => Origen.Vendedor;
    public string CantidadTexto => $"{Origen.CantidadVentas} venta(s)";
    public string TotalFormateado => MonedaHelper.Formatear(Origen.TotalVentas, conSigno: true);
}

public sealed class AlertaStockReporteVm
{
    public required AlertaStockReport Origen { get; init; }
    public string Nombre => Origen.Nombre;
    public string StockTexto => Origen.EsPesable
        ? $"{Origen.Stock / 1000.0:0.##} Kg"
        : $"{Origen.Stock} un.";

    public Color FondoColor => Origen.Stock <= 0
        ? Color.FromArgb("#FEE2E2")
        : Color.FromArgb("#FEF3C7");

    public Color TextoColor => Origen.Stock <= 0
        ? Color.FromArgb("#B91C1C")
        : Color.FromArgb("#B45309");
}

public partial class ReportesPage : ContentPage
{
    private readonly Usuario? _usuarioActual;
    private bool _inicializando;

    public ReportesPage(Usuario? usuario = null)
    {
        _usuarioActual = usuario;
        InitializeComponent();

        _inicializando = true;
        DpDesde.Date = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        DpHasta.Date = DateTime.Today;
        _inicializando = false;
    }

    public async Task CargarDatosAsync()
    {
        try
        {
            var services = Application.Current?.Handler?.MauiContext?.Services
                ?? IPlatformApplication.Current?.Services;
            var scopeFactory = services?.GetService<IServiceScopeFactory>();
            if (scopeFactory is null)
                return;

            DateTime desde = DpDesde.Date ?? DateTime.Today;
            DateTime hasta = DpHasta.Date ?? DateTime.Today;
            if (hasta < desde)
            {
                hasta = desde;
                _inicializando = true;
                DpHasta.Date = hasta;
                _inicializando = false;
            }

            using var scope = scopeFactory.CreateScope();
            var reporteService = scope.ServiceProvider.GetRequiredService<ReporteService>();
            var r = await reporteService.ObtenerReporteGeneralAsync(desde, hasta);

            RenderizarKpis(r);
            RenderizarComparativa(r.ComparativaMensual);

            CvMediosPago.ItemsSource = r.PorMedioPago.Select(x => new MedioPagoReporteVm { Origen = x }).ToList();
            CvTopProductos.ItemsSource = r.TopProductos.Select(x => new TopProductoReporteVm { Origen = x }).ToList();
            CvTopVendedores.ItemsSource = r.TopVendedores.Select(x => new TopVendedorReporteVm { Origen = x }).ToList();
            CvAlertasStock.ItemsSource = r.AlertasStock.Select(x => new AlertaStockReporteVm { Origen = x }).ToList();
        }
        catch (Exception ex)
        {
            var pagina = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
            await pagina.DisplayAlertAsync("Reportes", $"Error al generar reporte: {ex.Message}", "Aceptar");
        }
    }

    private void RenderizarKpis(ReporteGeneralResult r)
    {
        LblKpiVentas.Text = MonedaHelper.Formatear(r.VentasBrutas, conSigno: true);

        if (r.VentasPeriodoAnterior > 0)
        {
            double varPct = ((double)(r.VentasBrutas - r.VentasPeriodoAnterior) / r.VentasPeriodoAnterior) * 100.0;
            string signo = varPct >= 0 ? "+" : "";
            LblKpiVentasVar.Text = $"{r.CantidadVentas} venta(s) • {signo}{varPct:0.0}% vs. anterior";
            LblKpiVentasVar.TextColor = varPct >= 0 ? Color.FromArgb("#10B981") : Color.FromArgb("#EF4444");
        }
        else
        {
            LblKpiVentasVar.Text = $"{r.CantidadVentas} venta(s) registradas";
            LblKpiVentasVar.TextColor = Color.FromArgb("#64748B");
        }

        LblKpiGanancia.Text = MonedaHelper.Formatear(r.GananciaNetaProductos, conSigno: true);
        double margenPct = r.VentasNetas > 0 ? ((double)r.GananciaNetaProductos / r.VentasNetas) * 100.0 : 0;
        LblKpiMargen.Text = $"Margen neto s/venta: {margenPct:0.0}%";

        LblKpiMercaderia.Text = MonedaHelper.Formatear(r.ComprasMercaderia, conSigno: true);
        LblKpiGastos.Text = MonedaHelper.Formatear(r.GastosInternos, conSigno: true);

        LblKpiUtilidad.Text = MonedaHelper.Formatear(r.UtilidadOperacionalEstimada, conSigno: true);
        LblKpiUtilidad.TextColor = r.UtilidadOperacionalEstimada >= 0
            ? Color.FromArgb("#10B981")
            : Color.FromArgb("#EF4444");
        LblKpiTicketProm.Text = $"Ticket prom.: {MonedaHelper.Formatear(r.TicketPromedio, conSigno: true)}";
    }

    private void RenderizarComparativa(ComparativaMensualReport c)
    {
        LblSubComparativa.Text = $"{c.NombreMesActual} vs. {c.NombreMesAnterior}";
        LblColMesActual.Text = c.NombreMesActual.ToUpperInvariant();
        LblColMesAnterior.Text = c.NombreMesAnterior.ToUpperInvariant();

        LblCompVentasAct.Text = MonedaHelper.Formatear(c.VentasActual, conSigno: true);
        LblCompVentasAnt.Text = MonedaHelper.Formatear(c.VentasAnterior, conSigno: true);
        AplicarVariacion(LblCompVentasVar, c.VentasActual, c.VentasAnterior, positivoEsBueno: true);
        AplicarVariacion(LblVarMensualBadge, c.VentasActual, c.VentasAnterior, positivoEsBueno: true);

        LblCompCantAct.Text = c.CantidadActual.ToString("N0");
        LblCompCantAnt.Text = c.CantidadAnterior.ToString("N0");
        AplicarVariacion(LblCompCantVar, c.CantidadActual, c.CantidadAnterior, positivoEsBueno: true);

        LblCompMercAct.Text = MonedaHelper.Formatear(c.ComprasActual, conSigno: true);
        LblCompMercAnt.Text = MonedaHelper.Formatear(c.ComprasAnterior, conSigno: true);
        AplicarVariacion(LblCompMercVar, c.ComprasActual, c.ComprasAnterior, positivoEsBueno: false);

        LblCompGastoAct.Text = MonedaHelper.Formatear(c.GastosActual, conSigno: true);
        LblCompGastoAnt.Text = MonedaHelper.Formatear(c.GastosAnterior, conSigno: true);
        AplicarVariacion(LblCompGastoVar, c.GastosActual, c.GastosAnterior, positivoEsBueno: false);
    }

    private static void AplicarVariacion(Label lbl, int actual, int anterior, bool positivoEsBueno)
    {
        if (anterior <= 0)
        {
            lbl.Text = actual > 0 ? "+100%" : "0%";
            lbl.TextColor = Color.FromArgb("#64748B");
            return;
        }

        double pct = ((double)(actual - anterior) / anterior) * 100.0;
        string signo = pct >= 0 ? "+" : "";
        lbl.Text = $"{signo}{pct:0.0}%";

        bool esBueno = positivoEsBueno ? pct >= 0 : pct <= 0;
        lbl.TextColor = esBueno ? Color.FromArgb("#10B981") : Color.FromArgb("#EF4444");
    }

    private async void OnFechaChanged(object? sender, DateChangedEventArgs e)
    {
        if (!_inicializando)
            await CargarDatosAsync();
    }

    private async void OnFiltroHoyClicked(object? sender, EventArgs e)
        => await AplicarRangoAsync(DateTime.Today, DateTime.Today);

    private async void OnFiltroAyerClicked(object? sender, EventArgs e)
    {
        var ayer = DateTime.Today.AddDays(-1);
        await AplicarRangoAsync(ayer, ayer);
    }

    private async void OnFiltroSemanaClicked(object? sender, EventArgs e)
        => await AplicarRangoAsync(DateTime.Today.AddDays(-6), DateTime.Today);

    private async void OnFiltroMesClicked(object? sender, EventArgs e)
        => await AplicarRangoAsync(new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1), DateTime.Today);

    private async void OnFiltroMesAnteriorClicked(object? sender, EventArgs e)
    {
        var inicioAct = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        await AplicarRangoAsync(inicioAct.AddMonths(-1), inicioAct.AddDays(-1));
    }

    private async void OnFiltroAnioClicked(object? sender, EventArgs e)
        => await AplicarRangoAsync(new DateTime(DateTime.Today.Year, 1, 1), DateTime.Today);

    private async Task AplicarRangoAsync(DateTime desde, DateTime hasta)
    {
        _inicializando = true;
        DpDesde.Date = desde;
        DpHasta.Date = hasta;
        _inicializando = false;
        await CargarDatosAsync();
    }

    private async void OnRecargarClicked(object? sender, EventArgs e)
    {
        await CargarDatosAsync();
    }
}
