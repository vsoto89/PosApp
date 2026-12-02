using SistemaPOS.Core.Helpers;
using SistemaPOS.Core.Models;
using SistemaPOS.Core.Services;
using SistemaPOS.Maui.Modals;

namespace SistemaPOS.Maui.Pages;

public partial class CajaPage : ContentPage
{
    private readonly Usuario? _usuarioActual;
    private readonly IServiceProvider? _services;
    private bool _formateandoPagaCon;

    private CajaTurno? _turnoActual;
    private string _tipoDocSeleccionado = "Boleta Electrónica";
    private string _medioPagoSeleccionado = "Efectivo";
    private int _totalCobrarActual = 0;

    public event Func<Task<int?>>? AbrirCajaSolicitada;

    public CajaPage(Usuario? usuario = null)
    {
        _usuarioActual = usuario;
        _services = Application.Current?.Handler?.MauiContext?.Services
            ?? IPlatformApplication.Current?.Services;

        InitializeComponent();
        LblTotalCobrar.Text = MonedaHelper.Formatear(_totalCobrarActual, conSigno: true);
        LblVuelto.Text = MonedaHelper.Formatear(0, conSigno: true);
        ActualizarEstadoCajaUI();
    }

    private INavigation? ObtenerNavegacionModal()
    {
        if (Navigation?.ModalStack is not null)
        {
            return Navigation;
        }

        return Application.Current?.Windows.FirstOrDefault()?.Page?.Navigation;
    }

    private void ActualizarEstadoCajaUI()
    {
        bool estaAbierta = _turnoActual is not null &&
                           _turnoActual.Estado.Equals("Abierta", StringComparison.OrdinalIgnoreCase);

        OverlayCajaCerrada.IsVisible = !estaAbierta;

        if (estaAbierta && _turnoActual is not null)
        {
            BtnAbrirCaja.Text = "🔒 Cerrar Caja";
            BtnAbrirCaja.TextColor = Color.FromArgb("#EF4444");
            BtnAbrirCaja.BorderColor = Color.FromArgb("#FECACA");

            LblEstadoTag.Text = "🟢 CAJA ABIERTA";
            LblEstadoTag.TextColor = Color.FromArgb("#10B981");
            LblEstadoDetalle.Text = $"Turno #{_turnoActual.CajaTurnoID}";
            LblHoraApertura.Text = _turnoActual.FechaApertura.ToString("HH:mm:ss");
            LblFondoInicial.Text = MonedaHelper.Formatear(_turnoActual.MontoInicial, conSigno: true);
        }
        else
        {
            BtnAbrirCaja.Text = "🔓 Abrir Caja";
            BtnAbrirCaja.TextColor = Color.FromArgb("#7C3AED");
            BtnAbrirCaja.BorderColor = Color.FromArgb("#C4B5FD");

            LblEstadoTag.Text = "🔴 CAJA CERRADA";
            LblEstadoTag.TextColor = Color.FromArgb("#EF4444");
            LblEstadoDetalle.Text = "Turno --";
            LblHoraApertura.Text = "--:--";
            LblFondoInicial.Text = MonedaHelper.Formatear(0, conSigno: true);
        }
    }

    private async void OnAbrirCajaClicked(object? sender, EventArgs e)
    {
        bool estaAbierta = _turnoActual is not null &&
                           _turnoActual.Estado.Equals("Abierta", StringComparison.OrdinalIgnoreCase);

        if (estaAbierta && _turnoActual is not null)
        {
            bool confirmar = await DisplayAlertAsync(
                "Cerrar Caja",
                $"¿Deseas cerrar el Turno #{_turnoActual.CajaTurnoID}?",
                "Cerrar Turno",
                "Cancelar");

            if (!confirmar)
            {
                return;
            }

            _turnoActual = null;
            ActualizarEstadoCajaUI();
            return;
        }

        if (AbrirCajaSolicitada is null)
        {
            await DisplayAlertAsync("Error", "No se pudo conectar la apertura de caja con la ventana principal.", "Aceptar");
            return;
        }

        int? montoInicial = await AbrirCajaSolicitada.Invoke();
        if (montoInicial is null)
        {
            return;
        }

        AplicarAperturaTurno(montoInicial.Value);
    }

    public void AplicarAperturaTurno(int montoInicial)
    {
        string usuario = _usuarioActual?.NombreUsuario ?? "admin";
        int horasTurno = (_usuarioActual?.HorasTurno ?? 0) > 0 ? _usuarioActual!.HorasTurno : 9;

        if (_services is not null)
        {
            using var scope = _services.CreateScope();
            _ = scope.ServiceProvider.GetService<CajaService>();
        }

        _turnoActual = new CajaTurno
        {
            Usuario = usuario,
            FechaApertura = DateTime.Now,
            FechaLimite = DateTime.Now.AddHours(horasTurno),
            MontoInicial = montoInicial,
            Estado = "Abierta"
        };

        LblUltimaActualizacion.Text = $"🕒 Última actualización: {DateTime.Now:HH:mm:ss}";
        ActualizarEstadoCajaUI();
    }

    private async void OnVerResumenClicked(object? sender, EventArgs e)
    {
        if (_turnoActual is null)
        {
            await DisplayAlertAsync("Caja Cerrada", "Debes abrir un turno para consultar el resumen.", "Entendido");
            return;
        }

        await DisplayAlertAsync(
            $"Resumen Turno #{_turnoActual.CajaTurnoID}",
            $"Usuario: {_turnoActual.Usuario}\nApertura: {_turnoActual.FechaApertura:dd/MM/yyyy HH:mm}\nFondo inicial: {MonedaHelper.Formatear(_turnoActual.MontoInicial, conSigno: true)}",
            "Cerrar");
    }

    private void OnSeleccionarDocClicked(object? sender, EventArgs e)
    {
        if (sender is not Button btn)
        {
            return;
        }

        bool esBoleta = btn == BtnDocBoleta;
        _tipoDocSeleccionado = esBoleta ? "Boleta Electrónica" : "Factura Electrónica";

        EstilizarBotonDoc(BtnDocBoleta, esBoleta);
        EstilizarBotonDoc(BtnDocFactura, !esBoleta);
    }

    private static void EstilizarBotonDoc(Button btn, bool activo)
    {
        if (activo)
        {
            btn.BackgroundColor = Color.FromArgb("#7C3AED");
            btn.TextColor = Colors.White;
            btn.BorderColor = Color.FromArgb("#7C3AED");
            btn.BorderWidth = 0;
        }
        else
        {
            btn.BackgroundColor = Colors.White;
            btn.TextColor = Color.FromArgb("#0F172A");
            btn.BorderColor = Color.FromArgb("#CBD5E1");
            btn.BorderWidth = 1;
        }
    }

    private void OnSeleccionarPagoClicked(object? sender, EventArgs e)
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

        _medioPagoSeleccionado = btn.Text ?? "Efectivo";

        foreach (var item in botonesPago)
        {
            bool seleccionado = item == btn;
            item.BackgroundColor = seleccionado ? Color.FromArgb("#ECFDF5") : Colors.White;
            item.TextColor = seleccionado ? Color.FromArgb("#065F46") : Color.FromArgb("#0F172A");
            item.BorderColor = seleccionado ? Color.FromArgb("#10B981") : Color.FromArgb("#CBD5E1");
            item.BorderWidth = seleccionado ? 1.5 : 1;
        }

        TxtPagaCon.IsEnabled = _medioPagoSeleccionado.Contains("EFECTIVO", StringComparison.OrdinalIgnoreCase)
                            || _medioPagoSeleccionado.Contains("MÚLTIPLE", StringComparison.OrdinalIgnoreCase);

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
            int pagaCon = MonedaHelper.LimpiarEntero(entry.Text);
            string formateado = string.IsNullOrWhiteSpace(entry.Text)
                ? string.Empty
                : MonedaHelper.Formatear(pagaCon, conSigno: false);

            if (entry.Text != formateado)
            {
                entry.Text = formateado;
                entry.CursorPosition = formateado.Length;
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


}