using SistemaPOS.Core.Helpers;
using SistemaPOS.Core.Models;
using SistemaPOS.Core.Services;

namespace SistemaPOS.Maui.Pages;

public partial class CuentasPorCobrarPage : ContentPage
{
    private sealed record CuentaVm(CuentaPorCobrarResumen Resumen)
    {
        public int CuentaPorCobrarID => Resumen.Cuenta.CuentaPorCobrarID;
        public string ClienteNombre => Resumen.ClienteNombre;
        public string ClienteRut => Resumen.ClienteRut;
        public string Estado => Resumen.Cuenta.Estado;

        public string SubtituloTexto
        {
            get
            {
                string vence = Resumen.Cuenta.FechaVencimiento.HasValue
                    ? $" · Vence {Resumen.Cuenta.FechaVencimiento.Value:dd/MM/yyyy}"
                    : string.Empty;
                return $"{Resumen.DocumentoTexto} · {Resumen.Cuenta.FechaEmision:dd/MM/yyyy}{vence}";
            }
        }

        public string SaldoTexto => Resumen.Cuenta.Estado is "Pagada" or "Anulada"
            ? MonedaHelper.Formatear(Resumen.Cuenta.MontoOriginal, conSigno: true)
            : MonedaHelper.Formatear(Resumen.Cuenta.SaldoPendiente, conSigno: true);

        public Color SaldoColor => Resumen.Cuenta.Estado switch
        {
            "Pagada" => Color.FromArgb("#10B981"),
            "Anulada" => Color.FromArgb("#94A3B8"),
            _ => Color.FromArgb("#EF4444")
        };

        public Color EstadoBg => Resumen.Cuenta.Estado switch
        {
            "Pagada" => Color.FromArgb("#DCFCE7"),
            "Parcial" => Color.FromArgb("#FEF3C7"),
            "Anulada" => Color.FromArgb("#E2E8F0"),
            _ => Color.FromArgb("#FEE2E2")
        };

        public Color EstadoTextColor => Resumen.Cuenta.Estado switch
        {
            "Pagada" => Color.FromArgb("#166534"),
            "Parcial" => Color.FromArgb("#B45309"),
            "Anulada" => Color.FromArgb("#475569"),
            _ => Color.FromArgb("#B91C1C")
        };
    }

    private const int TamanoPagina = 100;
    private readonly Usuario? _usuarioActual;
    private readonly IServiceProvider? _services;
    private CuentaPorCobrarResumen? _cuentaSeleccionada;
    private int _limiteActual = TamanoPagina;
    private bool _formateandoMonto;
    private bool _cargando;

    public CuentasPorCobrarPage(Usuario? usuario = null)
    {
        _usuarioActual = usuario;
        _services = Application.Current?.Handler?.MauiContext?.Services
            ?? IPlatformApplication.Current?.Services;

        InitializeComponent();
        PkrEstado.ItemsSource = new List<string> { "Abiertas", "Pendiente", "Parcial", "Pagada", "Anulada", "Todas" };
        PkrEstado.SelectedIndex = 0;

        PkrMedioAbono.ItemsSource = new List<string> { "Efectivo", "Débito", "Crédito", "Transferencia", "Múltiple" };
        PkrMedioAbono.SelectedIndex = 0;
    }

    public async Task CargarDatosAsync()
    {
        if (_services is null || _cargando)
            return;

        _cargando = true;
        try
        {
            using var scope = _services.CreateScope();
            var cxcService = scope.ServiceProvider.GetRequiredService<CuentaPorCobrarService>();

            var kpis = await cxcService.ObtenerKpisAsync();
            LblKpiPorCobrar.Text = MonedaHelper.Formatear(kpis.TotalPorCobrar, conSigno: true);
            LblKpiClientesDeuda.Text = kpis.ClientesConDeuda.ToString();
            LblKpiAbiertas.Text = kpis.CuentasAbiertas.ToString();
            LblKpiCobradoHoy.Text = MonedaHelper.Formatear(kpis.CobradoHoy, conSigno: true);

            string filtroEstado = PkrEstado.SelectedItem?.ToString() ?? "Abiertas";
            string busqueda = TxtBuscar.Text ?? string.Empty;
            bool paginar = !string.Equals(filtroEstado, "Abiertas", StringComparison.OrdinalIgnoreCase);

            var lista = paginar
                ? await cxcService.ObtenerCuentasAsync(filtroEstado, busqueda, _limiteActual + 1)
                : await cxcService.ObtenerCuentasAsync(filtroEstado, busqueda);

            bool hayMas = paginar && lista.Count > _limiteActual;
            if (hayMas)
                lista = lista.Take(_limiteActual).ToList();

            var vms = lista.Select(r => new CuentaVm(r)).ToList();
            LstCuentas.ItemsSource = vms;
            LblContador.Text = $"Mostrando {vms.Count} cuenta(s)";
            BtnCargarMas.IsVisible = hayMas;

            if (_cuentaSeleccionada is not null)
            {
                var actualizada = vms.FirstOrDefault(x => x.CuentaPorCobrarID == _cuentaSeleccionada.Cuenta.CuentaPorCobrarID);
                if (actualizada is not null)
                {
                    LstCuentas.SelectedItem = actualizada;
                    MostrarDetalle(actualizada.Resumen);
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
            await pagina.DisplayAlertAsync("Cuentas por Cobrar", $"Error al cargar cuentas: {ex.Message}", "Aceptar");
        }
        finally
        {
            _cargando = false;
        }
    }

    private void OnBuscarTextChanged(object? sender, TextChangedEventArgs e)
    {
        _limiteActual = TamanoPagina;
        _ = CargarDatosAsync();
    }

    private void OnEstadoChanged(object? sender, EventArgs e)
    {
        _limiteActual = TamanoPagina;
        _ = CargarDatosAsync();
    }

    private void OnActualizarClicked(object? sender, EventArgs e)
    {
        _ = CargarDatosAsync();
    }

    private void OnCargarMasClicked(object? sender, EventArgs e)
    {
        _limiteActual += TamanoPagina;
        _ = CargarDatosAsync();
    }

    private void OnCuentaSeleccionadaChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not CuentaVm vm)
            return;

        MostrarDetalle(vm.Resumen);
    }

    private void MostrarDetalle(CuentaPorCobrarResumen resumen)
    {
        _cuentaSeleccionada = resumen;
        LblSinSeleccion.IsVisible = false;
        PanelDetalle.IsVisible = true;

        LblDetCliente.Text = string.IsNullOrWhiteSpace(resumen.ClienteRut)
            ? resumen.ClienteNombre
            : $"{resumen.ClienteNombre} ({resumen.ClienteRut})";
        string venceTxt = resumen.Cuenta.FechaVencimiento.HasValue
            ? $" · Vence: {resumen.Cuenta.FechaVencimiento.Value:dd/MM/yyyy}"
            : string.Empty;
        if (resumen.Cuenta.Estado is "Pendiente" or "Parcial" &&
            resumen.Cuenta.FechaVencimiento.HasValue &&
            resumen.Cuenta.FechaVencimiento.Value.Date < DateTime.Today)
        {
            venceTxt += " (VENCIDA)";
        }
        LblDetDocumento.Text = $"{resumen.DocumentoTexto} · Emitida {resumen.Cuenta.FechaEmision:dd/MM/yyyy HH:mm}{venceTxt}";

        if (resumen.LimiteCredito > 0)
        {
            int disponible = Math.Max(0, resumen.LimiteCredito - resumen.DeudaTotalCliente);
            LblDetCupo.Text = $"Deuda total cliente: {MonedaHelper.Formatear(resumen.DeudaTotalCliente, conSigno: true)} | Límite: {MonedaHelper.Formatear(resumen.LimiteCredito, conSigno: true)} | Cupo disp.: {MonedaHelper.Formatear(disponible, conSigno: true)}";
        }
        else
        {
            LblDetCupo.Text = $"Deuda total cliente: {MonedaHelper.Formatear(resumen.DeudaTotalCliente, conSigno: true)} (Sin límite fijo)";
        }

        LblDetOriginal.Text = MonedaHelper.Formatear(resumen.Cuenta.MontoOriginal, conSigno: true);
        LblDetPagado.Text = MonedaHelper.Formatear(resumen.Cuenta.MontoPagado, conSigno: true);
        LblDetSaldo.Text = MonedaHelper.Formatear(resumen.Cuenta.SaldoPendiente, conSigno: true);

        bool puedeAbonar = resumen.Cuenta.Estado is "Pendiente" or "Parcial" && resumen.Cuenta.SaldoPendiente > 0;
        PanelRegistrarAbono.IsVisible = puedeAbonar;
        if (puedeAbonar)
        {
            _formateandoMonto = true;
            TxtMontoAbono.Text = MonedaHelper.Formatear(resumen.Cuenta.SaldoPendiente, conSigno: false);
            _formateandoMonto = false;
            TxtObservacionAbono.Text = string.Empty;
        }

        RenderizarHistorialAbonos(resumen.Abonos);
    }

    private void LimpiarDetalle()
    {
        _cuentaSeleccionada = null;
        PanelDetalle.IsVisible = false;
        LblSinSeleccion.IsVisible = true;
        ListaAbonosContainer.Children.Clear();
    }

    private void RenderizarHistorialAbonos(List<AbonoCuentaPorCobrar> abonos)
    {
        bool oscuro = Application.Current?.RequestedTheme == AppTheme.Dark;
        ListaAbonosContainer.Children.Clear();

        if (abonos.Count == 0)
        {
            ListaAbonosContainer.Children.Add(new Label
            {
                Text = "Aún no se registran abonos para esta cuenta.",
                FontSize = 12,
                TextColor = Color.FromArgb(oscuro ? "#94A3B8" : "#64748B")
            });
            return;
        }

        foreach (var ab in abonos)
        {
            var card = new Border
            {
                Padding = new Thickness(10, 8),
                StrokeThickness = 1,
                Stroke = Color.FromArgb(oscuro ? "#334155" : "#E2E8F0"),
                BackgroundColor = Color.FromArgb(oscuro ? "#1E293B" : "#F8FAFC"),
                StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 8 }
            };

            var grid = new Grid
            {
                ColumnDefinitions =
                [
                    new ColumnDefinition(GridLength.Star),
                    new ColumnDefinition(GridLength.Auto),
                    new ColumnDefinition(GridLength.Auto)
                ],
                ColumnSpacing = 8
            };

            var left = new VerticalStackLayout { Spacing = 2 };
            left.Children.Add(new Label
            {
                Text = $"{ab.MedioPago} · {ab.Fecha:dd/MM/yyyy HH:mm}",
                FontSize = 12,
                FontAttributes = FontAttributes.Bold,
                TextColor = Color.FromArgb(oscuro ? "#F1F5F9" : "#0F172A")
            });

            string detalle = string.IsNullOrWhiteSpace(ab.Observacion)
                ? $"Operador: {ab.UsuarioOperador}"
                : $"{ab.UsuarioOperador} · {ab.Observacion}";
            left.Children.Add(new Label
            {
                Text = detalle,
                FontSize = 11,
                TextColor = Color.FromArgb(oscuro ? "#94A3B8" : "#64748B")
            });

            var montoLbl = new Label
            {
                Text = MonedaHelper.Formatear(ab.Monto, conSigno: true),
                FontSize = 13.5,
                FontAttributes = FontAttributes.Bold,
                VerticalOptions = LayoutOptions.Center,
                TextColor = Color.FromArgb("#10B981")
            };

            var btnImprimir = new Button
            {
                Text = "Imprimir",
                HeightRequest = 28,
                Padding = new Thickness(10, 0),
                CornerRadius = 6,
                FontSize = 11,
                FontAttributes = FontAttributes.Bold,
                VerticalOptions = LayoutOptions.Center,
                BackgroundColor = Color.FromArgb(oscuro ? "#172554" : "#EFF6FF"),
                TextColor = Color.FromArgb(oscuro ? "#93C5FD" : "#1D4ED8")
            };
            btnImprimir.Clicked += async (_, _) => await AbrirComprobanteAbonoAsync(ab);

            grid.Add(left, 0, 0);
            grid.Add(montoLbl, 1, 0);
            grid.Add(btnImprimir, 2, 0);
            card.Content = grid;
            ListaAbonosContainer.Children.Add(card);
        }
    }

    private void OnPagarTotalClicked(object? sender, EventArgs e)
    {
        if (_cuentaSeleccionada is null)
            return;

        _formateandoMonto = true;
        TxtMontoAbono.Text = MonedaHelper.Formatear(_cuentaSeleccionada.Cuenta.SaldoPendiente, conSigno: false);
        _formateandoMonto = false;
    }

    private void OnMontoAbonoChanged(object? sender, TextChangedEventArgs e)
    {
        if (_formateandoMonto || sender is not Entry entry)
            return;

        _formateandoMonto = true;
        try
        {
            string actual = entry.Text ?? string.Empty;
            if (string.IsNullOrWhiteSpace(actual))
            {
                entry.Text = string.Empty;
                return;
            }

            int valor = MonedaHelper.LimpiarEntero(actual);
            if (_cuentaSeleccionada is not null && valor > _cuentaSeleccionada.Cuenta.SaldoPendiente)
                valor = _cuentaSeleccionada.Cuenta.SaldoPendiente;

            string formateado = valor == 0 && !actual.Any(char.IsDigit)
                ? string.Empty
                : MonedaHelper.Formatear(valor, conSigno: false);

            if (entry.Text != formateado)
            {
                entry.Text = formateado;
                entry.Dispatcher.Dispatch(() =>
                {
                    entry.CursorPosition = formateado.Length;
                    entry.SelectionLength = 0;
                });
            }
        }
        finally
        {
            _formateandoMonto = false;
        }
    }

    private async void OnRegistrarAbonoClicked(object? sender, EventArgs e)
    {
        if (_cuentaSeleccionada is null || _services is null)
            return;

        var pagina = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
        int monto = MonedaHelper.LimpiarEntero(TxtMontoAbono.Text);
        if (monto <= 0)
        {
            await pagina.DisplayAlertAsync("Abono", "Ingresa un monto válido mayor a $ 0.", "Aceptar");
            return;
        }

        string medio = PkrMedioAbono.SelectedItem?.ToString() ?? "Efectivo";
        string operador = _usuarioActual?.NombreUsuario ?? _usuarioActual?.NombreCompleto ?? "Cajero";

        Modals.PagoMultipleResultado? resMultiple = null;
        if (medio == "Múltiple")
        {
            var modal = new Modals.PagoMultipleModal(monto, permitirCreditoLocal: false);
            await pagina.Navigation.PushModalAsync(modal);
            resMultiple = await modal.EsperarResultadoAsync();
            if (resMultiple is null)
                return;
        }

        BtnRegistrarAbono.IsEnabled = false;
        try
        {
            using var scope = _services.CreateScope();
            var cajaService = scope.ServiceProvider.GetRequiredService<CajaService>();
            var cxcService = scope.ServiceProvider.GetRequiredService<CuentaPorCobrarService>();
            var cfgService = scope.ServiceProvider.GetRequiredService<ConfiguracionService>();

            var turno = await cajaService.ObtenerTurnoAbiertoAsync(operador);
            if (turno is null)
            {
                await pagina.DisplayAlertAsync("Caja Cerrada", "Debes abrir un turno en Control de Caja antes de recibir un abono.", "Aceptar");
                return;
            }

            AbonoCuentaPorCobrar abonoRegistrado;
            if (resMultiple is not null)
            {
                string obsMultiple = string.IsNullOrWhiteSpace(TxtObservacionAbono.Text)
                    ? resMultiple.ResumenTexto
                    : $"{TxtObservacionAbono.Text.Trim()} ({resMultiple.ResumenTexto})";

                abonoRegistrado = await cxcService.RegistrarAbonoMultipleAsync(
                    _cuentaSeleccionada.Cuenta.CuentaPorCobrarID,
                    monto,
                    resMultiple.Desglose,
                    turno.CajaTurnoID,
                    operador,
                    obsMultiple);
            }
            else
            {
                abonoRegistrado = await cxcService.RegistrarAbonoAsync(
                    _cuentaSeleccionada.Cuenta.CuentaPorCobrarID,
                    monto,
                    medio,
                    turno.CajaTurnoID,
                    operador,
                    TxtObservacionAbono.Text);
            }

            var config = await cfgService.ObtenerConfiguracionAsync();
            await CargarDatosAsync();

            if (_cuentaSeleccionada is not null)
            {
                await pagina.Navigation.PushModalAsync(new Modals.BoletaPreviewModal(config, _cuentaSeleccionada, abonoRegistrado));
            }
            else
            {
                string msgVuelto = resMultiple is { Vuelto: > 0 }
                    ? $"\nVuelto: {MonedaHelper.Formatear(resMultiple.Vuelto, conSigno: true)}"
                    : string.Empty;
                await pagina.DisplayAlertAsync("Abono Registrado", $"Se registró el abono de {MonedaHelper.Formatear(monto, conSigno: true)} ({medio}) y se sumó al turno de caja abierto.{msgVuelto}", "Aceptar");
            }
        }
        catch (Exception ex)
        {
            await pagina.DisplayAlertAsync("Cuentas por Cobrar", ex.Message, "Aceptar");
        }
        finally
        {
            BtnRegistrarAbono.IsEnabled = true;
        }
    }

    private async Task AbrirComprobanteAbonoAsync(AbonoCuentaPorCobrar abono)
    {
        if (_cuentaSeleccionada is null || _services is null)
            return;

        var pagina = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
        try
        {
            using var scope = _services.CreateScope();
            var cfgService = scope.ServiceProvider.GetRequiredService<ConfiguracionService>();
            var config = await cfgService.ObtenerConfiguracionAsync();
            await pagina.Navigation.PushModalAsync(new Modals.BoletaPreviewModal(config, _cuentaSeleccionada, abono));
        }
        catch (Exception ex)
        {
            await pagina.DisplayAlertAsync("Comprobante", $"No se pudo abrir el comprobante: {ex.Message}", "Aceptar");
        }
    }
}
