using System.Text;
using Microsoft.Extensions.DependencyInjection;
using SistemaPOS.Core.Helpers;
using SistemaPOS.Core.Models;
using SistemaPOS.Core.Services;

namespace SistemaPOS.Maui.Pages;

public sealed class LibroCompraFilaVm
{
    public required Compra Origen { get; init; }
    public int CompraID => Origen.CompraID;
    public string FechaTexto => Origen.Fecha.ToString("dd/MM/yyyy");
    public string HoraTexto => Origen.Fecha.ToString("HH:mm");
    public string Documento => Origen.Documento;
    public string FolioTexto => Origen.FolioDocumento > 0 ? $"DTE N° {Origen.FolioDocumento}" : "Sin folio";
    public string ProveedorNombre => Origen.ProveedorNombre;
    public string RutOPago => string.IsNullOrWhiteSpace(Origen.ProveedorRut)
        ? Origen.FormaPago
        : $"{Origen.ProveedorRut} • {Origen.FormaPago}";

    public bool EsGasto => string.Equals(Origen.TipoCompra, "Gasto", StringComparison.OrdinalIgnoreCase);
    public string ClasificacionTexto => EsGasto ? (Origen.CategoriaGasto ?? "Gasto Interno") : "Mercadería";
    public Color ClasificacionColor => EsGasto ? Color.FromArgb("#D97706") : Color.FromArgb("#2563EB");

    private bool EsNotaCredito => Origen.TipoDocumento == 61;

    public string NetoFormateado => EsNotaCredito
        ? $"-{MonedaHelper.Formatear(Origen.Neto, conSigno: true)}"
        : MonedaHelper.Formatear(Origen.Neto, conSigno: true);

    public string IvaFormateado => EsNotaCredito
        ? $"-{MonedaHelper.Formatear(Origen.Iva, conSigno: true)}"
        : MonedaHelper.Formatear(Origen.Iva, conSigno: true);

    public string TotalFormateado => EsNotaCredito
        ? $"-{MonedaHelper.Formatear(Origen.Total, conSigno: true)}"
        : MonedaHelper.Formatear(Origen.Total, conSigno: true);
}

public partial class LibroComprasPage : ContentPage
{
    private readonly Usuario? _usuarioActual;
    private readonly List<LibroCompraFilaVm> _comprasVisibles = [];
    private LibroCompraFilaVm? _seleccionado;
    private bool _inicializando;
    private CancellationTokenSource? _ctsDebounce;

    public LibroComprasPage(Usuario? usuario = null)
    {
        _usuarioActual = usuario;
        InitializeComponent();
        InicializarFiltros();
        LimpiarDetalle();
    }

    private void InicializarFiltros()
    {
        _inicializando = true;

        PkrTipoDocumento.ItemsSource = new List<string>
        {
            "Todos los DTE SII",
            "Factura Electrónica (33)",
            "Factura Exenta (34)",
            "Nota de Crédito (61)",
            "Nota de Débito (56)"
        };
        PkrTipoDocumento.SelectedIndex = 0;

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

            int? tipoDoc = PkrTipoDocumento.SelectedIndex switch
            {
                1 => 33,
                2 => 34,
                3 => 61,
                4 => 56,
                _ => null
            };

            using var scope = scopeFactory.CreateScope();
            var compraService = scope.ServiceProvider.GetRequiredService<CompraService>();

            var lista = await compraService.ObtenerLibroComprasAsync(desde, hasta, tipoDoc, TxtBuscar.Text);
            int ivaDebito = await compraService.ObtenerIvaDebitoVentasAsync(desde, hasta);

            _comprasVisibles.Clear();
            foreach (var c in lista)
                _comprasVisibles.Add(new LibroCompraFilaVm { Origen = c });

            CvCompras.ItemsSource = null;
            CvCompras.ItemsSource = _comprasVisibles;

            ActualizarKpis(lista, ivaDebito);

            if (_seleccionado is not null)
            {
                var reSel = _comprasVisibles.FirstOrDefault(x => x.CompraID == _seleccionado.CompraID);
                if (reSel is not null)
                {
                    CvCompras.SelectedItem = reSel;
                    await CargarDetalleAsync(reSel);
                }
                else
                {
                    LimpiarDetalle();
                }
            }
        }
        catch (Exception ex)
        {
            var pagina = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
            await pagina.DisplayAlertAsync("Libro de Compras", $"Error al cargar registros: {ex.Message}", "Aceptar");
        }
    }

    private void ActualizarKpis(List<Compra> compras, int ivaDebito)
    {
        var positivos = compras.Where(c => c.TipoDocumento != 61).ToList();
        var notasCredito = compras.Where(c => c.TipoDocumento == 61).ToList();

        int neto = positivos.Sum(c => c.Neto) - notasCredito.Sum(c => c.Neto);
        int ivaCredito = positivos.Sum(c => c.Iva) - notasCredito.Sum(c => c.Iva);
        int total = positivos.Sum(c => c.Total) - notasCredito.Sum(c => c.Total);
        int balanceIva = ivaDebito - ivaCredito;

        LblCantidadDocs.Text = compras.Count.ToString();
        LblTotalNeto.Text = MonedaHelper.Formatear(neto, conSigno: true);
        LblTotalIvaCredito.Text = MonedaHelper.Formatear(ivaCredito, conSigno: true);
        LblTotalCompras.Text = MonedaHelper.Formatear(total, conSigno: true);

        LblTituloBalanceIva.Text = balanceIva >= 0
            ? "IVA a Pagar (Déb - Créd)"
            : "Remanente IVA a Favor";
        LblBalanceIva.Text = MonedaHelper.Formatear(Math.Abs(balanceIva), conSigno: true);
        LblBalanceIva.TextColor = balanceIva >= 0
            ? Color.FromArgb("#D97706")
            : Color.FromArgb("#10B981");

        LblPieGrilla.Text = $"Mostrando {compras.Count} documento(s) tributario(s)";
    }

    private async Task CargarDetalleAsync(LibroCompraFilaVm fila)
    {
        _seleccionado = fila;
        var c = fila.Origen;

        LblSubtituloDetalle.Text = fila.FolioTexto;
        LblDetDoc.Text = c.Documento;
        LblDetFecha.Text = c.Fecha.ToString("dd/MM/yyyy HH:mm");
        LblDetProveedor.Text = string.IsNullOrWhiteSpace(c.ProveedorRut)
            ? c.ProveedorNombre
            : $"{c.ProveedorNombre} ({c.ProveedorRut})";
        LblDetTipo.Text = fila.ClasificacionTexto;
        LblDetPago.Text = c.FormaPago;

        LblDetNeto.Text = fila.NetoFormateado;
        LblDetIva.Text = fila.IvaFormateado;
        LblDetTotal.Text = fila.TotalFormateado;

        try
        {
            var services = Application.Current?.Handler?.MauiContext?.Services
                ?? IPlatformApplication.Current?.Services;
            var scopeFactory = services?.GetService<IServiceScopeFactory>();
            if (scopeFactory is null)
                return;

            using var scope = scopeFactory.CreateScope();
            var compraService = scope.ServiceProvider.GetRequiredService<CompraService>();
            var detalles = await compraService.ObtenerDetallesAsync(c.CompraID);

            CvDetalles.ItemsSource = detalles
                .Select(d => new CompraDetalleVm { Origen = d })
                .ToList();
        }
        catch
        {
            CvDetalles.ItemsSource = null;
        }
    }

    private void LimpiarDetalle()
    {
        _seleccionado = null;
        LblSubtituloDetalle.Text = "Selecciona un documento SII";
        LblDetDoc.Text = "-";
        LblDetFecha.Text = "-";
        LblDetProveedor.Text = "-";
        LblDetTipo.Text = "-";
        LblDetPago.Text = "-";
        LblDetNeto.Text = "$ 0";
        LblDetIva.Text = "$ 0";
        LblDetTotal.Text = "$ 0";
        CvDetalles.ItemsSource = null;
    }

    private async void OnCompraSeleccionadaChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is LibroCompraFilaVm fila)
            await CargarDetalleAsync(fila);
        else
            LimpiarDetalle();
    }

    private async void OnFiltroTextoChanged(object? sender, TextChangedEventArgs e)
    {
        if (_inicializando)
            return;

        _ctsDebounce?.Cancel();
        _ctsDebounce = new CancellationTokenSource();
        var token = _ctsDebounce.Token;

        try
        {
            await Task.Delay(250, token);
            if (!token.IsCancellationRequested)
                await CargarDatosAsync();
        }
        catch (TaskCanceledException)
        {
        }
    }

    private async void OnBuscarCompleted(object? sender, EventArgs e)
    {
        _ctsDebounce?.Cancel();
        await CargarDatosAsync();
    }

    private async void OnFiltroSelectChanged(object? sender, EventArgs e)
    {
        if (!_inicializando)
            await CargarDatosAsync();
    }

    private async void OnFechaChanged(object? sender, DateChangedEventArgs e)
    {
        if (!_inicializando)
            await CargarDatosAsync();
    }

    private async void OnFiltroHoyClicked(object? sender, EventArgs e)
    {
        await AplicarRangoFechasAsync(DateTime.Today, DateTime.Today);
    }

    private async void OnFiltroAyerClicked(object? sender, EventArgs e)
    {
        var ayer = DateTime.Today.AddDays(-1);
        await AplicarRangoFechasAsync(ayer, ayer);
    }

    private async void OnFiltroSemanaClicked(object? sender, EventArgs e)
    {
        await AplicarRangoFechasAsync(DateTime.Today.AddDays(-6), DateTime.Today);
    }

    private async void OnFiltroMesClicked(object? sender, EventArgs e)
    {
        await AplicarRangoFechasAsync(new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1), DateTime.Today);
    }

    private async void OnFiltroMesAnteriorClicked(object? sender, EventArgs e)
    {
        var inicioMesActual = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        await AplicarRangoFechasAsync(inicioMesActual.AddMonths(-1), inicioMesActual.AddDays(-1));
    }

    private async void OnFiltroAnioClicked(object? sender, EventArgs e)
    {
        await AplicarRangoFechasAsync(new DateTime(DateTime.Today.Year, 1, 1), DateTime.Today);
    }

    private async Task AplicarRangoFechasAsync(DateTime desde, DateTime hasta)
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

    private async void OnExportarCsvClicked(object? sender, EventArgs e)
    {
        var pagina = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;

        if (_comprasVisibles.Count == 0)
        {
            await pagina.DisplayAlertAsync("Exportar CSV", "No hay documentos en la vista actual para exportar.", "Aceptar");
            return;
        }

        try
        {
            var sb = new StringBuilder();
            sb.AppendLine("Fecha;Hora;TipoDocumento;Documento;Folio;RUTProveedor;Proveedor;Clasificacion;FormaPago;Neto;IVACredito;Total");

            foreach (var fila in _comprasVisibles)
            {
                var c = fila.Origen;
                int signo = c.TipoDocumento == 61 ? -1 : 1;
                sb.AppendLine(string.Join(";",
                    c.Fecha.ToString("yyyy-MM-dd"),
                    c.Fecha.ToString("HH:mm:ss"),
                    c.TipoDocumento,
                    EscaparCsv(c.Documento),
                    c.FolioDocumento,
                    EscaparCsv(c.ProveedorRut),
                    EscaparCsv(c.ProveedorNombre),
                    EscaparCsv(fila.ClasificacionTexto),
                    EscaparCsv(c.FormaPago),
                    c.Neto * signo,
                    c.Iva * signo,
                    c.Total * signo));
            }

            string carpeta = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            if (string.IsNullOrWhiteSpace(carpeta) || !Directory.Exists(carpeta))
                carpeta = FileSystem.AppDataDirectory;

            string archivo = Path.Combine(carpeta, $"LibroCompras_{DateTime.Now:yyyyMMdd_HHmmss}.csv");
            await File.WriteAllTextAsync(archivo, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

            await pagina.DisplayAlertAsync("Exportar CSV", $"Libro de Compras exportado correctamente en:\n{archivo}", "Aceptar");
        }
        catch (Exception ex)
        {
            await pagina.DisplayAlertAsync("Exportar CSV", $"No se pudo exportar el archivo: {ex.Message}", "Aceptar");
        }
    }

    private static string EscaparCsv(string? valor)
    {
        if (string.IsNullOrEmpty(valor))
            return string.Empty;

        return valor.Replace(";", ",").Replace("\r", " ").Replace("\n", " ").Trim();
    }
}
