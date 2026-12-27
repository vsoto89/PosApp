using System.Text;
using Microsoft.Extensions.DependencyInjection;
using SistemaPOS.Core.Helpers;
using SistemaPOS.Core.Models;
using SistemaPOS.Core.Services;
using SistemaPOS.Maui.Modals;

namespace SistemaPOS.Maui.Pages;

public sealed class LibroVentaFilaVm
{
    public required Venta Origen { get; init; }
    public int VentaID => Origen.VentaID;
    public string FechaTexto => Origen.FecDoc.ToString("dd/MM/yyyy");
    public string HoraTexto => Origen.FecDoc.ToString("HH:mm");
    public string DocumentoTexto => Origen.Documento;

    public string FolioOTicketTexto
    {
        get
        {
            string baseTxt = Origen.NroDTE > 0
                ? $"DTE N° {Origen.NroDTE} (Ticket #{Origen.NroTicket:000000})"
                : $"Ticket #{Origen.NroTicket:000000}";

            if (Origen.TipoDocumento is 61 or 56 && Origen.DocReferenciaFolio is > 0)
            {
                string docRef = Origen.DocReferenciaTipo switch
                {
                    33 => "Factura",
                    61 => "Nota Crédito",
                    _ => "Boleta"
                };
                return $"DTE N° {Origen.NroDTE} • Ref: {docRef} N° {Origen.DocReferenciaFolio}";
            }

            return baseTxt;
        }
    }

    public string ClienteTexto => string.IsNullOrWhiteSpace(Origen.ClienteRut)
        ? Origen.ClienteNombre
        : $"{Origen.ClienteNombre} ({Origen.ClienteRut})";

    public string VendedorTexto => $"Vend: {Origen.Vendedor}";
    public string MedioPagoTexto => string.IsNullOrWhiteSpace(Origen.MedioPago) ? "-" : Origen.MedioPago;

    private bool EsNotaCreditoConMonto => Origen.TipoDocumento == 61 && Origen.CodRef is 1 or 3;

    public string NetoFormateado => EsNotaCreditoConMonto
        ? $"-{MonedaHelper.Formatear(Origen.Neto, conSigno: true)}"
        : MonedaHelper.Formatear(Origen.Neto, conSigno: true);

    public string IvaFormateado => EsNotaCreditoConMonto
        ? $"-{MonedaHelper.Formatear(Origen.Iva, conSigno: true)}"
        : MonedaHelper.Formatear(Origen.Iva, conSigno: true);

    public string TotalFormateado => EsNotaCreditoConMonto
        ? $"-{MonedaHelper.Formatear(Origen.Total, conSigno: true)}"
        : MonedaHelper.Formatear(Origen.Total, conSigno: true);
    public string EstadoTexto => Origen.Estado.ToUpperInvariant();

    public Color EstadoFondoColor => Origen.Estado switch
    {
        "Emitido" => Color.FromArgb("#DCFCE7"),
        "Pendiente" => Color.FromArgb("#FEF3C7"),
        "Anulado" => Color.FromArgb("#FEE2E2"),
        _ => Color.FromArgb("#E2E8F0")
    };

    public Color EstadoTextoColor => Origen.Estado switch
    {
        "Emitido" => Color.FromArgb("#15803D"),
        "Pendiente" => Color.FromArgb("#B45309"),
        "Anulado" => Color.FromArgb("#B91C1C"),
        _ => Color.FromArgb("#334155")
    };
}

public sealed class LibroVentaDetalleVm
{
    public required VentaDetalle Origen { get; init; }
    public bool EsNegativo { get; init; }
    public string NombreProducto => Origen.NombreProducto;
    public string CantidadTexto => string.Equals(Origen.Unidad, "gr", StringComparison.OrdinalIgnoreCase)
        ? (Origen.Cantidad >= 1000 ? $"{Origen.Cantidad / 1000m:0.###} Kg" : $"{Origen.Cantidad} g")
        : $"{Origen.Cantidad}x";
    public string SubtotalFormateado => EsNegativo
        ? $"-{MonedaHelper.Formatear(Origen.SubTotal, conSigno: true)}"
        : MonedaHelper.Formatear(Origen.SubTotal, conSigno: true);
}

public partial class LibroVentasPage : ContentPage
{
    private readonly Usuario? _usuarioActual;
    private readonly List<LibroVentaFilaVm> _ventasVisibles = [];
    private List<VentaDetalle> _detallesActuales = [];
    private LibroVentaFilaVm? _seleccionado;
    private bool _inicializandoFiltros;
    private CancellationTokenSource? _ctsDebounce;

    public LibroVentasPage(Usuario? usuario = null)
    {
        _usuarioActual = usuario;
        InitializeComponent();
        InicializarFiltros();
        LimpiarDetalle();
    }

    private void InicializarFiltros()
    {
        _inicializandoFiltros = true;

        PkrTipoDocumento.ItemsSource = new List<string>
        {
            "Todos los documentos",
            "Boleta Electrónica (39)",
            "Factura Electrónica (33)",
            "Nota de Crédito (61)",
            "Nota de Débito (56)"
        };
        PkrTipoDocumento.SelectedIndex = 0;

        DpDesde.Date = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        DpHasta.Date = DateTime.Today;

        _inicializandoFiltros = false;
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
                _inicializandoFiltros = true;
                DpHasta.Date = hasta;
                _inicializandoFiltros = false;
            }

            int? tipoDoc = PkrTipoDocumento.SelectedIndex switch
            {
                1 => 39,
                2 => 33,
                3 => 61,
                4 => 56,
                _ => null
            };

            string? busqueda = TxtBuscar.Text;

            using var scope = scopeFactory.CreateScope();
            var ventaService = scope.ServiceProvider.GetRequiredService<VentaService>();
            var ventas = await ventaService.ObtenerLibroVentasAsync(desde, hasta, tipoDoc, estado: null, busqueda);

            _ventasVisibles.Clear();
            foreach (var v in ventas)
                _ventasVisibles.Add(new LibroVentaFilaVm { Origen = v });

            CvVentas.ItemsSource = null;
            CvVentas.ItemsSource = _ventasVisibles;

            ActualizarResumenKpi(ventas);

            if (_seleccionado is not null)
            {
                var reSeleccion = _ventasVisibles.FirstOrDefault(x => x.VentaID == _seleccionado.VentaID);
                if (reSeleccion is not null)
                {
                    CvVentas.SelectedItem = reSeleccion;
                    await CargarDetalleAsync(reSeleccion);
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
            await pagina.DisplayAlertAsync("Libro de Ventas", $"Error al cargar registros: {ex.Message}", "Aceptar");
        }
    }

    private void ActualizarResumenKpi(List<Venta> ventas)
    {
        var positivos = ventas.Where(v =>
            v.Estado == "Emitido" &&
            (v.TipoDocumento is 39 or 33 || (v.TipoDocumento == 56 && v.CodRef is 1 or 3))).ToList();
        var ncParciales = ventas.Where(v => v.Estado == "Emitido" && v.TipoDocumento == 61 && v.CodRef == 3).ToList();
        int anulados = ventas.Count(v => v.Estado == "Anulado");

        int docsValidos = ventas.Count(v => v.Estado == "Emitido");
        int neto = positivos.Sum(v => v.Neto) - ncParciales.Sum(v => v.Neto);
        int iva = positivos.Sum(v => v.Iva) - ncParciales.Sum(v => v.Iva);
        int total = positivos.Sum(v => v.Total) - ncParciales.Sum(v => v.Total);

        LblCantidadDocs.Text = docsValidos.ToString();
        LblTotalNeto.Text = MonedaHelper.Formatear(neto, conSigno: true);
        LblTotalIva.Text = MonedaHelper.Formatear(iva, conSigno: true);
        LblTotalVentas.Text = MonedaHelper.Formatear(total, conSigno: true);

        LblPieGrilla.Text = anulados > 0
            ? $"Mostrando {ventas.Count} documento(s) • {anulados} anulado(s) por NC"
            : $"Mostrando {ventas.Count} documento(s) emitido(s)";
    }

    private async Task CargarDetalleAsync(LibroVentaFilaVm fila)
    {
        _seleccionado = fila;
        var v = fila.Origen;

        LblSubtituloDetalle.Text = fila.FolioOTicketTexto;
        LblDetDocumento.Text = v.Documento;
        LblDetFecha.Text = v.FecDoc.ToString("dd/MM/yyyy HH:mm");
        LblDetCliente.Text = fila.ClienteTexto;
        LblDetVendedor.Text = $"{v.Vendedor} ({v.UsuarioOperador})";
        LblDetMedioPago.Text = string.IsNullOrWhiteSpace(v.MedioPago) ? "-" : v.MedioPago;

        bool tieneRef = v.DocReferenciaFolio is > 0 || !string.IsNullOrWhiteSpace(v.RazonRef);
        LblDetRefTitulo.IsVisible = tieneRef;
        LblDetReferencia.IsVisible = tieneRef;
        if (tieneRef)
        {
            string docRef = v.DocReferenciaTipo switch
            {
                33 => "Factura",
                61 => "NC",
                _ => "Boleta"
            };
            LblDetReferencia.Text = v.DocReferenciaFolio is > 0
                ? $"{docRef} N° {v.DocReferenciaFolio} (Cod.{v.CodRef}) • {v.RazonRef}"
                : v.RazonRef ?? "-";
        }

        bool esNcNegativa = v.TipoDocumento == 61 && v.CodRef is 1 or 3;
        string prefijo = esNcNegativa ? "-" : string.Empty;

        LblDetSubTotal.Text = $"{prefijo}{MonedaHelper.Formatear(v.SubTotal, conSigno: true)}";
        LblDetDescuento.Text = $"{prefijo}{MonedaHelper.Formatear(v.Descuento, conSigno: true)}";
        LblDetNeto.Text = $"{prefijo}{MonedaHelper.Formatear(v.Neto, conSigno: true)}";
        LblDetIva.Text = $"{prefijo}{MonedaHelper.Formatear(v.Iva, conSigno: true)}";
        LblDetTotal.Text = $"{prefijo}{MonedaHelper.Formatear(v.Total, conSigno: true)}";

        BadgeEstadoDetalle.BackgroundColor = fila.EstadoFondoColor;
        LblBadgeEstadoDetalle.Text = fila.EstadoTexto;
        LblBadgeEstadoDetalle.TextColor = fila.EstadoTextoColor;
        BadgeEstadoDetalle.IsVisible = true;

        bool puedeNotaCredito = string.Equals(v.Estado, "Emitido", StringComparison.OrdinalIgnoreCase)
            && v.TipoDocumento is 39 or 33;
        BtnNotaCredito.IsEnabled = puedeNotaCredito;
        BtnNotaCredito.Opacity = puedeNotaCredito ? 1.0 : 0.45;

        bool puedeNotaDebito = string.Equals(v.Estado, "Emitido", StringComparison.OrdinalIgnoreCase)
            && v.TipoDocumento is 39 or 33 or 61;
        BtnNotaDebito.IsEnabled = puedeNotaDebito;
        BtnNotaDebito.Opacity = puedeNotaDebito ? 1.0 : 0.45;

        BtnVistaPreviaDoc.IsEnabled = true;
        BtnVistaPreviaDoc.Opacity = 1.0;

        try
        {
            var services = Application.Current?.Handler?.MauiContext?.Services
                ?? IPlatformApplication.Current?.Services;
            var scopeFactory = services?.GetService<IServiceScopeFactory>();
            if (scopeFactory is null)
                return;

            using var scope = scopeFactory.CreateScope();
            var ventaService = scope.ServiceProvider.GetRequiredService<VentaService>();
            var detalles = await ventaService.ObtenerDetallesAsync(v.VentaID);
            _detallesActuales = detalles;

            CvDetalles.ItemsSource = detalles
                .Select(d => new LibroVentaDetalleVm { Origen = d, EsNegativo = esNcNegativa })
                .ToList();
        }
        catch
        {
            _detallesActuales = [];
            CvDetalles.ItemsSource = null;
        }
    }

    private void LimpiarDetalle()
    {
        _seleccionado = null;
        LblSubtituloDetalle.Text = "Selecciona un registro para ver su desglose";
        BadgeEstadoDetalle.IsVisible = false;
        LblDetDocumento.Text = "-";
        LblDetFecha.Text = "-";
        LblDetCliente.Text = "-";
        LblDetVendedor.Text = "-";
        LblDetMedioPago.Text = "-";
        LblDetRefTitulo.IsVisible = false;
        LblDetReferencia.IsVisible = false;
        LblDetReferencia.Text = "-";
        LblDetSubTotal.Text = "$ 0";
        LblDetDescuento.Text = "$ 0";
        LblDetNeto.Text = "$ 0";
        LblDetIva.Text = "$ 0";
        LblDetTotal.Text = "$ 0";
        _detallesActuales = [];
        CvDetalles.ItemsSource = null;
        BtnNotaCredito.IsEnabled = false;
        BtnNotaCredito.Opacity = 0.45;
        BtnNotaDebito.IsEnabled = false;
        BtnNotaDebito.Opacity = 0.45;
        BtnVistaPreviaDoc.IsEnabled = false;
        BtnVistaPreviaDoc.Opacity = 0.45;
    }

    private async void OnVentaSeleccionadaChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is LibroVentaFilaVm fila)
            await CargarDetalleAsync(fila);
        else
            LimpiarDetalle();
    }

    private async void OnFiltroTextoChanged(object? sender, TextChangedEventArgs e)
    {
        if (_inicializandoFiltros)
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
        if (_inicializandoFiltros)
            return;

        await CargarDatosAsync();
    }

    private async void OnFechaChanged(object? sender, DateChangedEventArgs e)
    {
        if (_inicializandoFiltros)
            return;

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
        var inicioMes = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        await AplicarRangoFechasAsync(inicioMes, DateTime.Today);
    }

    private async void OnFiltroMesAnteriorClicked(object? sender, EventArgs e)
    {
        var inicioMesActual = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        var inicioMesAnterior = inicioMesActual.AddMonths(-1);
        var finMesAnterior = inicioMesActual.AddDays(-1);
        await AplicarRangoFechasAsync(inicioMesAnterior, finMesAnterior);
    }

    private async void OnFiltroAnioClicked(object? sender, EventArgs e)
    {
        var inicioAnio = new DateTime(DateTime.Today.Year, 1, 1);
        await AplicarRangoFechasAsync(inicioAnio, DateTime.Today);
    }

    private async Task AplicarRangoFechasAsync(DateTime desde, DateTime hasta)
    {
        _inicializandoFiltros = true;
        DpDesde.Date = desde;
        DpHasta.Date = hasta;
        _inicializandoFiltros = false;

        await CargarDatosAsync();
    }

    private async void OnRecargarClicked(object? sender, EventArgs e)
    {
        await CargarDatosAsync();
    }

    private async void OnVistaPreviaDocClicked(object? sender, EventArgs e)
    {
        if (_seleccionado is null)
            return;

        var pagina = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
        try
        {
            var services = Application.Current?.Handler?.MauiContext?.Services
                ?? IPlatformApplication.Current?.Services;
            var scopeFactory = services?.GetService<IServiceScopeFactory>();

            ConfiguracionPos config = new();
            if (scopeFactory is not null)
            {
                using var scope = scopeFactory.CreateScope();
                var cfgService = scope.ServiceProvider.GetRequiredService<ConfiguracionService>();
                config = await cfgService.ObtenerConfiguracionAsync();
            }

            await pagina.Navigation.PushModalAsync(new BoletaPreviewModal(config, _seleccionado.Origen, _detallesActuales));
        }
        catch (Exception ex)
        {
            await pagina.DisplayAlertAsync("Vista Previa", $"No se pudo abrir la vista previa: {ex.Message}", "Aceptar");
        }
    }

    private async void OnNotaCreditoClicked(object? sender, EventArgs e)
    {
        await EmitirNotaAjusteAsync(61);
    }

    private async void OnNotaDebitoClicked(object? sender, EventArgs e)
    {
        await EmitirNotaAjusteAsync(56);
    }

    private async Task EmitirNotaAjusteAsync(int tipoDocumentoNota)
    {
        if (_seleccionado is null)
            return;

        var pagina = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
        SaldoNotaCreditoInfo? saldo = null;

        if (tipoDocumentoNota == 61)
        {
            var servicesInit = Application.Current?.Handler?.MauiContext?.Services
                ?? IPlatformApplication.Current?.Services;
            var scopeFactoryInit = servicesInit?.GetService<IServiceScopeFactory>();
            if (scopeFactoryInit is not null)
            {
                using var scopeInit = scopeFactoryInit.CreateScope();
                var vsInit = scopeInit.ServiceProvider.GetRequiredService<VentaService>();
                saldo = await vsInit.ObtenerSaldoNotaCreditoAsync(_seleccionado.VentaID);
            }
        }

        var modal = new NotaCreditoModal(_seleccionado.Origen, tipoDocumentoNota, _detallesActuales, saldo);
        await pagina.Navigation.PushModalAsync(modal);

        var resultado = await modal.EsperarResultadoAsync();
        if (resultado is null)
            return;

        try
        {
            var services = Application.Current?.Handler?.MauiContext?.Services
                ?? IPlatformApplication.Current?.Services;
            var scopeFactory = services?.GetService<IServiceScopeFactory>();
            if (scopeFactory is null)
                return;

            string operador = _usuarioActual?.NombreUsuario ?? "Sistema";

            using var scope = scopeFactory.CreateScope();
            var ventaService = scope.ServiceProvider.GetRequiredService<VentaService>();
            var nota = await ventaService.EmitirNotaAjusteAsync(
                _seleccionado.VentaID,
                tipoDocumentoNota,
                resultado.CodRef,
                resultado.RazonRef,
                resultado.MontoCorreccionBruto,
                operador,
                resultado.DevolverStock,
                resultado.ItemsDevolucion);

            await CargarDatosAsync();
            string nombreNota = tipoDocumentoNota == 56 ? "Nota de Débito Electrónica" : "Nota de Crédito Electrónica";
            await pagina.DisplayAlertAsync(
                $"{nombreNota} Emitida",
                $"Se emitió la {nombreNota} N° {nota.NroDTE} referenciando a {_seleccionado.DocumentoTexto} N° {_seleccionado.Origen.NroDTE}.",
                "Aceptar");
        }
        catch (Exception ex)
        {
            await pagina.DisplayAlertAsync("Error al emitir nota", ex.Message, "Aceptar");
        }
    }

    private async void OnExportarCsvClicked(object? sender, EventArgs e)
    {
        var pagina = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;

        if (_ventasVisibles.Count == 0)
        {
            await pagina.DisplayAlertAsync("Exportar CSV", "No hay documentos en la vista actual para exportar.", "Aceptar");
            return;
        }

        try
        {
            var sb = new StringBuilder();
            sb.AppendLine("Fecha;Hora;TipoDocumento;Documento;NroDTE;NroTicket;Cliente;RUT;Vendedor;MedioPago;SubTotal;Descuento;Neto;IVA;Total;Estado");

            foreach (var fila in _ventasVisibles)
            {
                var v = fila.Origen;
                sb.AppendLine(string.Join(";",
                    v.FecDoc.ToString("yyyy-MM-dd"),
                    v.FecDoc.ToString("HH:mm:ss"),
                    v.TipoDocumento,
                    EscaparCsv(v.Documento),
                    v.NroDTE,
                    v.NroTicket,
                    EscaparCsv(v.ClienteNombre),
                    EscaparCsv(v.ClienteRut),
                    EscaparCsv(v.Vendedor),
                    EscaparCsv(v.MedioPago),
                    v.SubTotal,
                    v.Descuento,
                    v.Neto,
                    v.Iva,
                    v.Total,
                    EscaparCsv(v.Estado)));
            }

            string carpeta = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            if (string.IsNullOrWhiteSpace(carpeta) || !Directory.Exists(carpeta))
                carpeta = FileSystem.AppDataDirectory;

            string archivo = Path.Combine(carpeta, $"LibroVentas_{DateTime.Now:yyyyMMdd_HHmmss}.csv");
            await File.WriteAllTextAsync(archivo, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

            await pagina.DisplayAlertAsync("Exportar CSV", $"Libro de Ventas exportado correctamente en:\n{archivo}", "Aceptar");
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
