using SistemaPOS.Core.Helpers;
using SistemaPOS.Core.Models;
using SistemaPOS.Core.Services;
using SistemaPOS.Maui.Modals;
using SistemaPOS.Maui.Helpers;

namespace SistemaPOS.Maui.Pages;

public partial class CajaPage : ContentPage
{
    private readonly Usuario? _usuarioActual;
    private readonly IServiceProvider? _services;
    private bool _formateandoPagaCon;
    private bool _cargandoEstado;

    private CajaTurno? _turnoActual;
    private TicketPendienteVm? _ticketSeleccionado;
    private string _tipoDocSeleccionado = "Boleta Electrónica";
    private string _medioPagoSeleccionado = "Efectivo";
    private int _totalCobrarActual = 0;
    private Modals.PagoMultipleResultado? _pagoMultipleResultado;

    public event Func<Task<int?>>? AbrirCajaSolicitada;
    public event Func<CajaTurno, Task<bool>>? ExtenderTurnoSolicitada;
    public event Func<CajaTurno, Task<ResultadoCierreCaja?>>? CerrarCajaSolicitada;

    public CajaPage(Usuario? usuario = null)
    {
        _usuarioActual = usuario;
        _services = Application.Current?.Handler?.MauiContext?.Services
            ?? IPlatformApplication.Current?.Services;

        InitializeComponent();
        if (Application.Current is not null)
        {
            Application.Current.RequestedThemeChanged += (_, _) => ActualizarColoresDinamicosTema();
        }
        LblTotalCobrar.Text = MonedaHelper.Formatear(_totalCobrarActual, conSigno: true);
        LblVuelto.Text = MonedaHelper.Formatear(0, conSigno: true);
        ActualizarEstadoCajaUI();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await CargarEstadoCajaDesdeDbAsync();
    }

    private string ObtenerUsuarioActual()
    {
        return string.IsNullOrWhiteSpace(_usuarioActual?.NombreUsuario)
            ? "admin"
            : _usuarioActual.NombreUsuario.Trim();
    }

    private int ObtenerHorasTurnoUsuario()
    {
        return (_usuarioActual?.HorasTurno ?? 0) > 0
            ? _usuarioActual!.HorasTurno
            : CajaService.HorasTurnoPorDefecto;
    }

    public async Task CargarEstadoCajaDesdeDbAsync()
    {
        if (_cargandoEstado)
        {
            return;
        }

        if (_services is null)
        {
            await DisplayAlertAsync(
                "Error de Configuración",
                "No se pudo resolver el contenedor de servicios para conectar con la base de datos.",
                "Aceptar");
            return;
        }

        _cargandoEstado = true;
        try
        {
            string usuario = ObtenerUsuarioActual();

            using var scope = _services.CreateScope();
            var cajaService = scope.ServiceProvider.GetRequiredService<CajaService>();

            _turnoActual = await cajaService.ObtenerTurnoAbiertoAsync(usuario);
            LblUltimaActualizacion.Text = $"Última actualización: {DateTime.Now:HH:mm:ss}";
            ActualizarEstadoCajaUI();
            if (_turnoActual is not null)
            {
                await CargarTicketsPendientesAsync();
            }

            var turnosExpirados = await cajaService.ObtenerTurnosExpiradosDeOtrosAsync(usuario);
            if (turnosExpirados.Count > 0)
            {
                string detalle = string.Join("\n", turnosExpirados.Select(t =>
                    $"• Turno #{t.CajaTurnoID} ({t.Usuario}) — venció el {t.FechaLimite:dd/MM/yyyy HH:mm}"));

                await DisplayAlertAsync(
                    "Turnos Expirados Detectados",
                    $"Existen {turnosExpirados.Count} turno(s) abierto(s) fuera de horario:\n\n{detalle}",
                    "Entendido");
            }
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync(
                "Error de Base de Datos",
                $"No se pudo consultar el estado de caja en MySQL:\n{ex.Message}",
                "Aceptar");
        }
        finally
        {
            _cargandoEstado = false;
        }
    }

    private readonly FontImageSource _iconoBtnCaja = new()
    {
        FontFamily = "MaterialIcons",
        Size = 15
    };

    private bool EstaTurnoAbierto =>
        _turnoActual is not null &&
        _turnoActual.Estado.Equals("Abierta", StringComparison.OrdinalIgnoreCase);

    private bool EstaTurnoExpirado =>
        EstaTurnoAbierto &&
        _turnoActual!.FechaLimite.HasValue &&
        DateTime.Now > _turnoActual.FechaLimite.Value;

    private Task MostrarAlertaAsync(string titulo, string mensaje, string cancelar = "Aceptar")
    {
        var paginaActiva = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
        return paginaActiva.DisplayAlertAsync(titulo, mensaje, cancelar);
    }

    private void ActualizarEstadoCajaUI()
    {
        bool abierta = EstaTurnoAbierto;
        bool expirado = EstaTurnoExpirado;
        bool bloqueada = !abierta || expirado;

        OverlayCajaCerrada.IsVisible = bloqueada;
        GridZonaOperativa.IsEnabled = !bloqueada;
        ActualizarColoresDinamicosTema();
        BtnAbrirCaja.ImageSource = _iconoBtnCaja;

        if (abierta && _turnoActual is not null)
        {
            BtnAbrirCaja.Text = " Cerrar Caja";
            BtnAbrirCaja.TextColor = Color.FromArgb("#EF4444");
            BtnAbrirCaja.BorderColor = Color.FromArgb("#FECACA");
            _iconoBtnCaja.Glyph = IconosPos.CandadoCerrado;
            _iconoBtnCaja.Color = Color.FromArgb("#EF4444");

            if (expirado)
            {
                LblEstadoIcono.Text = IconosPos.CandadoCerrado;
                LblEstadoIcono.TextColor = Color.FromArgb("#EF4444");
                LblEstadoTag.Text = "TURNO VENCIDO";
                LblEstadoTag.TextColor = Color.FromArgb("#EF4444");

                LblOverlayIcono.Text = IconosPos.CandadoCerrado;
                LblOverlayIcono.TextColor = Color.FromArgb("#D97706");
                LblOverlayTitulo.Text = $"TURNO LÍMITE ALCANZADO ({_turnoActual.FechaLimite:dd/MM HH:mm})";
                LblOverlayMensaje.Text = "Su jornada ha expirado. Solicite una extensión autorizada a un Administrador o realice el arqueo de cierre.";
                BtnSolicitarExtensionOverlay.IsVisible = true;
            }
            else
            {
                LblEstadoIcono.Text = IconosPos.CandadoAbierto;
                LblEstadoIcono.TextColor = Color.FromArgb("#10B981");
                LblEstadoTag.Text = "CAJA ABIERTA";
                LblEstadoTag.TextColor = Color.FromArgb("#10B981");
                BtnSolicitarExtensionOverlay.IsVisible = false;
            }

            LblEstadoDetalle.Text = $"Turno #{_turnoActual.CajaTurnoID}";
            LblHoraApertura.Text = _turnoActual.FechaApertura.ToString("HH:mm:ss");
            LblFondoInicial.Text = MonedaHelper.Formatear(_turnoActual.MontoInicial, conSigno: true);
        }
        else
        {
            BtnAbrirCaja.Text = " Abrir Caja";
            BtnAbrirCaja.TextColor = Color.FromArgb("#7C3AED");
            BtnAbrirCaja.BorderColor = Color.FromArgb("#C4B5FD");
            _iconoBtnCaja.Glyph = IconosPos.CandadoAbierto;
            _iconoBtnCaja.Color = Color.FromArgb("#7C3AED");

            LblEstadoIcono.Text = IconosPos.CandadoCerrado;
            LblEstadoIcono.TextColor = Color.FromArgb("#EF4444");
            LblEstadoTag.Text = "CAJA CERRADA";
            LblEstadoTag.TextColor = Color.FromArgb("#EF4444");
            LblEstadoDetalle.Text = "Turno --";
            LblHoraApertura.Text = "--:--";
            LblFondoInicial.Text = MonedaHelper.Formatear(0, conSigno: true);

            LblOverlayIcono.Text = IconosPos.CandadoCerrado;
            LblOverlayIcono.TextColor = Color.FromArgb("#D97706");
            LblOverlayTitulo.Text = "LA CAJA SE ENCUENTRA CERRADA";
            LblOverlayMensaje.Text = "Presione el botón 'Abrir Caja' para iniciar su jornada.";
            BtnSolicitarExtensionOverlay.IsVisible = false;
        }
    }

    private async void OnSolicitarExtensionOverlayClicked(object? sender, EventArgs e)
    {
        if (_turnoActual is null || ExtenderTurnoSolicitada is null)
        {
            return;
        }

        BtnSolicitarExtensionOverlay.IsEnabled = false;
        try
        {
            bool extendido = await ExtenderTurnoSolicitada.Invoke(_turnoActual);
            if (!extendido)
            {
                return;
            }

            await Task.Delay(50);

            if (_services is not null)
            {
                using var scope = _services.CreateScope();
                var cajaService = scope.ServiceProvider.GetRequiredService<CajaService>();
                var turnoRefrescado = await cajaService.ObtenerTurnoAbiertoAsync(ObtenerUsuarioActual());

                if (turnoRefrescado is not null)
                {
                    _turnoActual = turnoRefrescado;
                }
            }
            else
            {
                await CargarEstadoCajaDesdeDbAsync();
            }

            LblUltimaActualizacion.Text = $"Última actualización: {DateTime.Now:HH:mm:ss}";
            await Dispatcher.DispatchAsync(ActualizarEstadoCajaUI);

            if (!EstaTurnoExpirado)
            {
                await MostrarAlertaAsync(
                    "Turno Extendido",
                    $"Nuevo límite: {_turnoActual?.FechaLimite:dd/MM/yyyy HH:mm}.",
                    "Aceptar");
            }
        }
        finally
        {
            BtnSolicitarExtensionOverlay.IsEnabled = true;
        }
    }

    private async void OnAbrirCajaClicked(object? sender, EventArgs e)
    {
        if (_services is null)
        {
            await MostrarAlertaAsync("Error", "No hay conexión disponible con los servicios de base de datos.", "Aceptar");
            return;
        }

        bool estaAbierta = _turnoActual is not null &&
                           _turnoActual.Estado.Equals("Abierta", StringComparison.OrdinalIgnoreCase);

        if (estaAbierta && _turnoActual is not null)
        {
            // Al presionar "Cerrar Caja" abre directamente CerrarCajaModal (si venció, el modal pide clave de Admin)
            await CerrarTurnoEnDbAsync();
            return;
        }

        if (AbrirCajaSolicitada is null)
        {
            await MostrarAlertaAsync("Error", "No se pudo conectar la apertura de caja con la ventana principal.", "Aceptar");
            return;
        }

        int? montoInicial = await AbrirCajaSolicitada.Invoke();
        if (montoInicial is null)
        {
            return;
        }

        await AplicarAperturaTurnoAsync(montoInicial.Value);
    }

    public async Task AplicarAperturaTurnoAsync(int montoInicial)
    {
        if (_services is null)
        {
            await MostrarAlertaAsync("Error", "No se encontró el contenedor de servicios.");
            return;
        }

        try
        {
            string usuario = ObtenerUsuarioActual();
            int horasTurno = ObtenerHorasTurnoUsuario();

            using var scope = _services.CreateScope();
            var cajaService = scope.ServiceProvider.GetRequiredService<CajaService>();

            _turnoActual = await cajaService.AbrirTurnoAsync(usuario, montoInicial, horasTurno);
            LblUltimaActualizacion.Text = $"Última actualización: {DateTime.Now:HH:mm:ss}";
            ActualizarEstadoCajaUI();
        }
        catch (Exception ex)
        {
            await MostrarAlertaAsync(
                "Error al Abrir Caja",
                $"No se pudo registrar la apertura de turno en MySQL:\n{ex.Message}");
        }
    }

    private async Task CerrarTurnoEnDbAsync()
    {
        if (_turnoActual is null || _services is null)
        {
            return;
        }

        if (CerrarCajaSolicitada is null)
        {
            await MostrarAlertaAsync("Error", "No se pudo conectar el cierre de caja con la ventana principal.");
            return;
        }

        ResultadoCierreCaja? resultado = await CerrarCajaSolicitada.Invoke(_turnoActual);
        if (resultado is null || !resultado.Cerrado)
        {
            return;
        }

        try
        {
            using var scope = _services.CreateScope();
            var cajaService = scope.ServiceProvider.GetRequiredService<CajaService>();

            bool cerrado = await cajaService.CerrarTurnoAsync(
                turnoId: _turnoActual.CajaTurnoID,
                efectivoReal: resultado.EfectivoReal,
                observaciones: resultado.Observaciones,
                montoEfectivoVentas: resultado.MontoEfectivoVentas,
                montoTarjetaVentas: resultado.MontoTarjetaVentas,
                montoTransferenciaVentas: resultado.MontoTransferenciaVentas,
                montoCreditoComercial: resultado.MontoCreditoComercial,
                usuarioAdminAutorizador: resultado.UsuarioAdminAutorizador,
                cierrePorExpiracion: resultado.CierrePorExpiracion);

            if (!cerrado)
            {
                await MostrarAlertaAsync("Aviso", "El turno ya no figuraba como abierto en la base de datos.");
            }

            _turnoActual = null;
            LblUltimaActualizacion.Text = $"Última actualización: {DateTime.Now:HH:mm:ss}";
            ActualizarEstadoCajaUI();

            await MostrarAlertaAsync(
                "Turno Cerrado",
                "El cierre de caja fue registrado correctamente.");
        }
        catch (Exception ex)
        {
            await MostrarAlertaAsync(
                "Error al Cerrar Caja",
                $"No se pudo guardar el cierre del turno en MySQL:\n{ex.Message}");
        }
    }

    private async void OnVerResumenClicked(object? sender, EventArgs e)
    {
        if (_turnoActual is null || _services is null)
        {
            await MostrarAlertaAsync("Caja Cerrada", "Debes abrir un turno para consultar el resumen.", "Entendido");
            return;
        }

        try
        {
            using var scope = _services.CreateScope();
            var cajaService = scope.ServiceProvider.GetRequiredService<CajaService>();

            var turnoDb = await cajaService.ObtenerTurnoAbiertoAsync(ObtenerUsuarioActual()) ?? _turnoActual;
            _turnoActual = turnoDb;

            int efectivoEsperado = turnoDb.MontoInicial + turnoDb.MontoEfectivoVentas;

            string mensaje =
                $"Usuario: {turnoDb.Usuario}\n" +
                $"Apertura: {turnoDb.FechaApertura:dd/MM/yyyy HH:mm}\n" +
                $"Límite turno: {turnoDb.FechaLimite:dd/MM/yyyy HH:mm} (+{turnoDb.HorasExtendidas}h ext.)\n\n" +
                $"Fondo inicial: {MonedaHelper.Formatear(turnoDb.MontoInicial, conSigno: true)}\n" +
                $"Ventas efectivo: {MonedaHelper.Formatear(turnoDb.MontoEfectivoVentas, conSigno: true)}\n" +
                $"Ventas tarjeta: {MonedaHelper.Formatear(turnoDb.MontoTarjetaVentas, conSigno: true)}\n" +
                $"Ventas transferencia: {MonedaHelper.Formatear(turnoDb.MontoTransferenciaVentas, conSigno: true)}\n" +
                $"Crédito comercial: {MonedaHelper.Formatear(turnoDb.MontoCreditoComercial, conSigno: true)}\n\n" +
                $"Efectivo esperado en caja: {MonedaHelper.Formatear(efectivoEsperado, conSigno: true)}";

            await MostrarAlertaAsync($"Resumen Turno #{turnoDb.CajaTurnoID}", mensaje, "Cerrar");
        }
        catch (Exception ex)
        {
            await MostrarAlertaAsync("Error", $"No se pudo leer el resumen desde MySQL:\n{ex.Message}");
        }
    }

    private void OnSeleccionarDocClicked(object? sender, EventArgs e)
    {
        if (sender is not Button btn)
        {
            return;
        }

        if (btn == BtnDocFactura)
            _tipoDocSeleccionado = "Factura Electrónica";
        else if (btn == BtnDocGuia)
            _tipoDocSeleccionado = "Guía de Despacho Electrónica";
        else
            _tipoDocSeleccionado = "Boleta Electrónica";

        EstilizarBotonDoc(BtnDocBoleta, btn == BtnDocBoleta);
        EstilizarBotonDoc(BtnDocFactura, btn == BtnDocFactura);
        EstilizarBotonDoc(BtnDocGuia, btn == BtnDocGuia);
    }

    private static bool EsTemaOscuro =>
        Application.Current?.UserAppTheme == AppTheme.Dark ||
        (Application.Current?.UserAppTheme == AppTheme.Unspecified &&
         Application.Current?.RequestedTheme == AppTheme.Dark);

    private void ActualizarColoresDinamicosTema()
    {
        bool esBoleta = _tipoDocSeleccionado.Contains("Boleta", StringComparison.OrdinalIgnoreCase);
        bool esFactura = _tipoDocSeleccionado.Contains("Factura", StringComparison.OrdinalIgnoreCase);
        bool esGuia = _tipoDocSeleccionado.Contains("Guía", StringComparison.OrdinalIgnoreCase);
        EstilizarBotonDoc(BtnDocBoleta, esBoleta);
        EstilizarBotonDoc(BtnDocFactura, esFactura);
        EstilizarBotonDoc(BtnDocGuia, esGuia);

        Button[] botonesPago =
        [
            BtnPagoEfectivo,
            BtnPagoDebito,
            BtnPagoCredito,
            BtnPagoCreditoComercial,
            BtnPagoTransferencia,
            BtnPagoMultiple
        ];

        foreach (var item in botonesPago)
        {
            bool seleccionado = string.Equals(item.Text?.Trim(), _medioPagoSeleccionado.Trim(), StringComparison.OrdinalIgnoreCase);
            EstilizarBotonPago(item, seleccionado);
        }
    }

    private static void EstilizarBotonDoc(Button btn, bool activo)
    {
        if (activo)
        {
            btn.BackgroundColor = Color.FromArgb("#7C3AED");
            btn.TextColor = Colors.White;
            btn.BorderColor = Color.FromArgb("#7C3AED");
            btn.BorderWidth = 0;
            if (btn.ImageSource is FontImageSource iconActivo)
            {
                iconActivo.Color = Colors.White;
            }
        }
        else
        {
            btn.SetAppThemeColor(Button.BackgroundColorProperty, Colors.White, Color.FromArgb("#273549"));
            btn.SetAppThemeColor(Button.TextColorProperty, Color.FromArgb("#0F172A"), Color.FromArgb("#F1F5F9"));
            btn.SetAppThemeColor(Button.BorderColorProperty, Color.FromArgb("#CBD5E1"), Color.FromArgb("#334155"));
            btn.BorderWidth = 1;
            if (btn.ImageSource is FontImageSource iconInactivo)
            {
                iconInactivo.Color = EsTemaOscuro ? Color.FromArgb("#F1F5F9") : Color.FromArgb("#0F172A");
            }
        }
    }

    private static void EstilizarBotonPago(Button item, bool seleccionado)
    {
        if (seleccionado)
        {
            item.SetAppThemeColor(Button.BackgroundColorProperty, Color.FromArgb("#ECFDF5"), Color.FromArgb("#064E3B"));
            item.SetAppThemeColor(Button.TextColorProperty, Color.FromArgb("#065F46"), Color.FromArgb("#6EE7B7"));
            item.BorderColor = Color.FromArgb("#10B981");
            item.BorderWidth = 1.5;
            if (item.ImageSource is FontImageSource iconSel)
            {
                iconSel.Color = Color.FromArgb("#10B981");
            }
        }
        else
        {
            item.SetAppThemeColor(Button.BackgroundColorProperty, Colors.White, Color.FromArgb("#273549"));
            item.SetAppThemeColor(Button.TextColorProperty, Color.FromArgb("#0F172A"), Color.FromArgb("#F1F5F9"));
            item.SetAppThemeColor(Button.BorderColorProperty, Color.FromArgb("#CBD5E1"), Color.FromArgb("#334155"));
            item.BorderWidth = 1;
            if (item.ImageSource is FontImageSource iconNoSel)
            {
                iconNoSel.Color = EsTemaOscuro ? Color.FromArgb("#F1F5F9") : Color.FromArgb("#0F172A");
            }
        }
    }

    private async void OnSeleccionarPagoClicked(object? sender, EventArgs e)
    {
        if (sender is not Button btn)
        {
            return;
        }

        Button[] botonesPago =
        [
            BtnPagoEfectivo,
            BtnPagoDebito,
            BtnPagoCredito,
            BtnPagoCreditoComercial,
            BtnPagoTransferencia,
            BtnPagoMultiple
        ];

        if (btn == BtnPagoMultiple)
        {
            if (_ticketSeleccionado is null)
            {
                await DisplayAlertAsync("Pago Múltiple", "Primero selecciona un ticket pendiente para ingresar el desglose.", "Aceptar");
                return;
            }

            var pagina = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
            var modal = new Modals.PagoMultipleModal(_ticketSeleccionado.Total, _pagoMultipleResultado?.Desglose);
            await pagina.Navigation.PushModalAsync(modal);
            var resultado = await modal.EsperarResultadoAsync();
            if (resultado is null)
            {
                return;
            }

            _pagoMultipleResultado = resultado;
            _medioPagoSeleccionado = "Múltiple";

            foreach (var item in botonesPago)
            {
                EstilizarBotonPago(item, item == btn);
            }

            TxtPagaCon.IsEnabled = false;
            _formateandoPagaCon = true;
            TxtPagaCon.Text = MonedaHelper.Formatear(resultado.TotalIngresado, conSigno: false);
            _formateandoPagaCon = false;

            RecalcularVuelto();
            return;
        }

        _pagoMultipleResultado = null;
        _medioPagoSeleccionado = NormalizarNombreMedioPago(btn.Text);

        foreach (var item in botonesPago)
        {
            EstilizarBotonPago(item, item == btn);
        }

        TxtPagaCon.IsEnabled = _medioPagoSeleccionado.Contains("EFECTIVO", StringComparison.OrdinalIgnoreCase);

        RecalcularVuelto();
    }

    private void OnPagaConTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (_formateandoPagaCon || sender is not Entry entry)
        {
            return;
        }

        _formateandoPagaCon = true;
        try
        {
            string actual = entry.Text ?? string.Empty;

            if (string.IsNullOrWhiteSpace(actual))
            {
                if (entry.Text != string.Empty)
                {
                    entry.Text = string.Empty;
                }
                RecalcularVuelto();
                return;
            }

            int pagaCon = MonedaHelper.LimpiarEntero(actual);
            string formateado = pagaCon == 0 && !actual.Any(char.IsDigit)
                ? string.Empty
                : MonedaHelper.Formatear(pagaCon, conSigno: false);

            if (entry.Text != formateado)
            {
                entry.Text = formateado;
                entry.Dispatcher.Dispatch(() =>
                {
                    entry.CursorPosition = formateado.Length;
                    entry.SelectionLength = 0;
                });
            }

            RecalcularVuelto();
        }
        finally
        {
            _formateandoPagaCon = false;
        }
    }

    private void RecalcularVuelto()
    {
        int pagaCon = MonedaHelper.LimpiarEntero(TxtPagaCon.Text);
        int vuelto = pagaCon > _totalCobrarActual ? pagaCon - _totalCobrarActual : 0;
        LblVuelto.Text = MonedaHelper.Formatear(vuelto, conSigno: true);
    }

    private async Task CargarTicketsPendientesAsync()
    {
        if (_services is null)
            return;

        try
        {
            using var scope = _services.CreateScope();
            var ventaService = scope.ServiceProvider.GetRequiredService<VentaService>();
            string filtro = (TxtBuscarTicket.Text ?? string.Empty).Trim();

            var tickets = await ventaService.ObtenerTicketsPendientesAsync(filtro);
            var lista = tickets.Select(v => new TicketPendienteVm(v)).ToList();

            LstTicketsPendientes.ItemsSource = lista;
            LblTotalResultados.Text = $"{lista.Count} ticket(s) encontrado(s)";
            LblUltimaActualizacion.Text = $"Última actualización: {DateTime.Now:HH:mm:ss}";

            if (_ticketSeleccionado is not null)
            {
                var actualizado = lista.FirstOrDefault(t => t.VentaID == _ticketSeleccionado.VentaID);
                if (actualizado is not null)
                {
                    LstTicketsPendientes.SelectedItem = actualizado;
                }
                else
                {
                    LimpiarSeleccionTicket();
                }
            }
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Error", $"No se pudieron cargar los tickets pendientes:\n{ex.Message}", "Aceptar");
        }
    }

    private void LimpiarSeleccionTicket()
    {
        _ticketSeleccionado = null;
        _pagoMultipleResultado = null;
        LstTicketsPendientes.SelectedItem = null;
        LstDetalleTicket.ItemsSource = null;
        _totalCobrarActual = 0;
        LblTotalCobrar.Text = MonedaHelper.Formatear(0, conSigno: true);
        BtnCobrarTicket.IsEnabled = false;
        BtnAnularTicket.IsEnabled = false;
        BtnVistaPrevia.IsEnabled = false;

        if (_medioPagoSeleccionado.Contains("MÚLTIPLE", StringComparison.OrdinalIgnoreCase))
        {
            _medioPagoSeleccionado = BtnPagoEfectivo.Text ?? "Efectivo";
            Button[] botonesPago =
            [
                BtnPagoEfectivo, BtnPagoDebito, BtnPagoCredito,
                BtnPagoCreditoComercial, BtnPagoTransferencia, BtnPagoMultiple
            ];
            foreach (var item in botonesPago)
                EstilizarBotonPago(item, item == BtnPagoEfectivo);
            TxtPagaCon.IsEnabled = true;
        }

        RecalcularVuelto();
    }

    private async void OnBuscarTicketChanged(object? sender, EventArgs e)
    {
        await CargarTicketsPendientesAsync();
    }

    private async void OnRecargarTicketsClicked(object? sender, EventArgs e)
    {
        await CargarTicketsPendientesAsync();
    }

    private async void OnLimpiarBusquedaTicketsClicked(object? sender, EventArgs e)
    {
        TxtBuscarTicket.Text = string.Empty;
        LimpiarSeleccionTicket();
        await CargarTicketsPendientesAsync();
    }

    private async void OnTicketSeleccionadoChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not TicketPendienteVm ticket || _services is null)
        {
            LimpiarSeleccionTicket();
            return;
        }

        _ticketSeleccionado = ticket;
        _totalCobrarActual = ticket.Total;
        LblTotalCobrar.Text = ticket.TotalFormateado;
        BtnCobrarTicket.IsEnabled = _turnoActual is not null;
        BtnAnularTicket.IsEnabled = true;
        BtnVistaPrevia.IsEnabled = true;
        RecalcularVuelto();

        try
        {
            using var scope = _services.CreateScope();
            var ventaService = scope.ServiceProvider.GetRequiredService<VentaService>();
            var detalles = await ventaService.ObtenerDetallesAsync(ticket.VentaID);
            LstDetalleTicket.ItemsSource = detalles.Select(d => new DetalleTicketVm(d)).ToList();
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Error", $"No se pudo cargar el detalle del ticket:\n{ex.Message}", "Aceptar");
        }
    }

    private async void OnCobrarTicketClicked(object? sender, EventArgs e)
    {
        if (_ticketSeleccionado is null || _turnoActual is null || _services is null)
            return;

        bool esMultiple = _medioPagoSeleccionado.Contains("MÚLTIPLE", StringComparison.OrdinalIgnoreCase);
        if (esMultiple && _pagoMultipleResultado is null)
        {
            var paginaModal = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
            var modal = new Modals.PagoMultipleModal(_ticketSeleccionado.Total);
            await paginaModal.Navigation.PushModalAsync(modal);
            var resultado = await modal.EsperarResultadoAsync();
            if (resultado is null)
                return;

            _pagoMultipleResultado = resultado;
            _formateandoPagaCon = true;
            TxtPagaCon.Text = MonedaHelper.Formatear(resultado.TotalIngresado, conSigno: false);
            _formateandoPagaCon = false;
            RecalcularVuelto();
        }

        int pagaCon = esMultiple && _pagoMultipleResultado is not null
            ? _pagoMultipleResultado.TotalIngresado
            : MonedaHelper.LimpiarEntero(TxtPagaCon.Text);
        if (_medioPagoSeleccionado.Contains("EFECTIVO", StringComparison.OrdinalIgnoreCase) &&
            pagaCon > 0 && pagaCon < _ticketSeleccionado.Total)
        {
            await DisplayAlertAsync("Monto insuficiente", "El monto ingresado en 'Paga con' es menor al total a cobrar.", "Aceptar");
            return;
        }

        bool esAbonoReserva = _ticketSeleccionado.Origen.DocReferenciaTipo == 900;
        int tipoDoc = ObtenerTipoDocumentoSeleccionado();

        bool requiereClientePorCredito = _medioPagoSeleccionado.Contains("Plazo", StringComparison.OrdinalIgnoreCase)
            || (esMultiple && (_pagoMultipleResultado?.Desglose.CreditoComercial ?? 0) > 0);

        if ((!esAbonoReserva && (tipoDoc == 33 || tipoDoc == 52) && (_ticketSeleccionado.Origen.ClienteID is null || string.IsNullOrWhiteSpace(_ticketSeleccionado.Origen.ClienteRut)))
            || (requiereClientePorCredito && _ticketSeleccionado.Origen.ClienteID is null))
        {
            var paginaCliente = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
            var modalCliente = new Modals.SeleccionarClienteModal(_services, permitirConsumidorFinal: false);
            await paginaCliente.Navigation.PushModalAsync(modalCliente);
            var sel = await modalCliente.EsperarResultadoAsync();
            if (sel?.Cliente is null)
            {
                string motivo = requiereClientePorCredito
                    ? "Para vender con A Plazo (Crédito Local) debes seleccionar un cliente registrado."
                    : "Para emitir Factura Electrónica debes seleccionar o crear un cliente con RUT.";
                await DisplayAlertAsync("Cliente requerido", motivo, "Aceptar");
                return;
            }

            using var scopeCli = _services.CreateScope();
            var ventaSvcCli = scopeCli.ServiceProvider.GetRequiredService<VentaService>();
            await ventaSvcCli.ActualizarClienteVentaAsync(
                _ticketSeleccionado.VentaID,
                sel.Cliente.ClienteID,
                sel.Cliente.Nombre,
                sel.Cliente.Rut);

            _ticketSeleccionado.Origen.ClienteID = sel.Cliente.ClienteID;
            _ticketSeleccionado.Origen.ClienteNombre = sel.Cliente.Nombre;
            _ticketSeleccionado.Origen.ClienteRut = sel.Cliente.Rut;
        }

        BtnCobrarTicket.IsEnabled = false;
        BtnAnularTicket.IsEnabled = false;
        BtnVistaPrevia.IsEnabled = false;
        try
        {
            using var scope = _services.CreateScope();
            var ventaService = scope.ServiceProvider.GetRequiredService<VentaService>();
            var cajaService = scope.ServiceProvider.GetRequiredService<CajaService>();
            var cfgService = scope.ServiceProvider.GetRequiredService<ConfiguracionService>();

            var resumenMultiple = _pagoMultipleResultado?.ResumenTexto;
            var emitida = await ventaService.CobrarTicketAsync(
                _ticketSeleccionado.VentaID,
                _turnoActual.CajaTurnoID,
                tipoDoc,
                esMultiple ? "Múltiple" : _medioPagoSeleccionado,
                pagaCon,
                esMultiple ? _pagoMultipleResultado?.Desglose : null);

            var config = await cfgService.ObtenerConfiguracionAsync();
            var detallesEmitidos = config.ImprimirAutomatico
                ? await ventaService.ObtenerDetallesAsync(emitida.VentaID)
                : [];

            _turnoActual = await cajaService.ObtenerTurnoAbiertoAsync(ObtenerUsuarioActual());

            TxtPagaCon.Text = string.Empty;
            LimpiarSeleccionTicket();
            await CargarTicketsPendientesAsync();

            if (config.ImprimirAutomatico)
            {
                var pagina = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
                await pagina.Navigation.PushModalAsync(new Modals.BoletaPreviewModal(config, emitida, detallesEmitidos));
            }
            else
            {
                string detalleMedio = string.IsNullOrWhiteSpace(resumenMultiple)
                    ? emitida.MedioPago
                    : $"{emitida.MedioPago} ({resumenMultiple})";
                await MostrarAlertaAsync(
                    "Cobro registrado",
                    $"{emitida.Documento} N° {emitida.NroDTE}\nMedio: {detalleMedio}\nTotal: {MonedaHelper.Formatear(emitida.Total, conSigno: true)}\nVuelto: {MonedaHelper.Formatear(emitida.Vuelto, conSigno: true)}");
            }
        }
        catch (Exception ex)
        {
            await MostrarAlertaAsync("Error al cobrar", ex.Message);
            BtnCobrarTicket.IsEnabled = _ticketSeleccionado is not null && _turnoActual is not null;
            BtnAnularTicket.IsEnabled = _ticketSeleccionado is not null;
        }
    }

    private async void OnVistaPreviaTicketClicked(object? sender, EventArgs e)
    {
        if (_ticketSeleccionado is null || _services is null)
            return;

        try
        {
            using var scope = _services.CreateScope();
            var cfgService = scope.ServiceProvider.GetRequiredService<ConfiguracionService>();
            var ventaService = scope.ServiceProvider.GetRequiredService<VentaService>();

            var config = await cfgService.ObtenerConfiguracionAsync();
            var detalles = await ventaService.ObtenerDetallesAsync(_ticketSeleccionado.VentaID);

            var origen = _ticketSeleccionado.Origen;
            int tipoDoc = ObtenerTipoDocumentoSeleccionado();
            int pagaCon = _medioPagoSeleccionado.Contains("Múltiple", StringComparison.OrdinalIgnoreCase) && _pagoMultipleResultado is not null
                ? _pagoMultipleResultado.TotalIngresado
                : MonedaHelper.LimpiarEntero(TxtPagaCon.Text);
            int vuelto = pagaCon > origen.Total ? pagaCon - origen.Total : 0;

            var ventaPreview = new SistemaPOS.Core.Models.Venta
            {
                VentaID = origen.VentaID,
                NroTicket = origen.NroTicket,
                NroDTE = origen.NroDTE,
                TipoDocumento = tipoDoc,
                Documento = tipoDoc switch
                {
                    33 => "Factura Electrónica",
                    52 => "Guía de Despacho Electrónica",
                    _ => "Boleta Electrónica"
                },
                FecDoc = DateTime.Now,
                SubTotal = origen.SubTotal,
                Descuento = origen.Descuento,
                Neto = origen.Neto,
                Iva = origen.Iva,
                Total = origen.Total,
                ClienteNombre = origen.ClienteNombre,
                ClienteRut = origen.ClienteRut,
                Vendedor = origen.Vendedor,
                UsuarioOperador = origen.UsuarioOperador,
                MedioPago = _medioPagoSeleccionado,
                Vuelto = vuelto
            };

            var pagina = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
            await pagina.Navigation.PushModalAsync(new Modals.BoletaPreviewModal(config, ventaPreview, detalles));
        }
        catch (Exception ex)
        {
            await MostrarAlertaAsync("Vista Previa", $"No se pudo abrir la vista previa: {ex.Message}");
        }
    }

    private int ObtenerTipoDocumentoSeleccionado()
    {
        if (_tipoDocSeleccionado.Contains("Factura", StringComparison.OrdinalIgnoreCase))
            return 33;
        if (_tipoDocSeleccionado.Contains("Guía", StringComparison.OrdinalIgnoreCase))
            return 52;
        return 39;
    }

    private static string NormalizarNombreMedioPago(string? raw)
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

    private async void OnAnularTicketClicked(object? sender, EventArgs e)
    {
        if (_ticketSeleccionado is null || _services is null)
            return;

        bool esAbono = _ticketSeleccionado.Origen.DocReferenciaTipo == 900;
        var paginaActiva = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
        bool confirmar = await paginaActiva.DisplayAlertAsync(
            esAbono ? "Anular Ticket de Abono" : "Anular Ticket",
            esAbono
                ? $"¿Seguro que deseas anular el Ticket de Abono {_ticketSeleccionado.NroTicketTexto}?\nEl pedido seguirá activo y no se modificará el stock."
                : $"¿Seguro que deseas anular el Ticket {_ticketSeleccionado.NroTicketTexto}?\nEl stock de los productos será devuelto al inventario.",
            "Sí, anular",
            "Cancelar");

        if (!confirmar)
            return;

        try
        {
            using var scope = _services.CreateScope();
            var ventaService = scope.ServiceProvider.GetRequiredService<VentaService>();
            await ventaService.AnularTicketPendienteAsync(_ticketSeleccionado.VentaID);

            LimpiarSeleccionTicket();
            await CargarTicketsPendientesAsync();
            await MostrarAlertaAsync(
                "Ticket Anulado",
                esAbono
                    ? "El ticket de abono fue anulado. El pedido no fue modificado ni se alteró el stock."
                    : "El ticket fue anulado y el stock fue devuelto al inventario.");
        }
        catch (Exception ex)
        {
            await MostrarAlertaAsync("Error al anular", ex.Message);
        }
    }

    private Task MostrarAlertaAsync(string titulo, string mensaje)
    {
        var paginaActiva = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
        return paginaActiva.DisplayAlertAsync(titulo, mensaje, "Aceptar");
    }

    private sealed class TicketPendienteVm(Venta v)
    {
        public Venta Origen => v;
        public int VentaID => v.VentaID;
        public int Total => v.Total;
        public string NroTicketTexto => $"#{v.NroTicket:D6}";
        public string ClienteTexto => v.ClienteNombre;
        public string SubtituloTexto => $"{v.FechaTicket:HH:mm}  •  {v.Vendedor}";
        public string TotalFormateado => MonedaHelper.Formatear(v.Total, conSigno: true);
    }

    private sealed class DetalleTicketVm(VentaDetalle d)
    {
        public string NombreProducto => d.NombreProducto;
        public string CantidadTexto => d.Unidad == "gr" ? $"{d.Cantidad}g" : $"{d.Cantidad}x";
        public string SubTotalFormateado => MonedaHelper.Formatear(d.SubTotal, conSigno: true);
    }
}