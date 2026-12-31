using SistemaPOS.Core.Helpers;
using SistemaPOS.Core.Models;
using SistemaPOS.Core.Services;

namespace SistemaPOS.Maui.Modals;

public sealed record ReservarPedidoResultado(
    Cliente? Cliente,
    DateTime FechaEntrega,
    bool RequiereDespacho,
    string DireccionDespacho,
    string TelefonoContacto,
    int Abono,
    string Observacion);

public partial class ReservarPedidoModal : ContentPage
{
    private readonly IServiceProvider _services;
    private readonly int _totalPedido;
    private readonly TaskCompletionSource<ReservarPedidoResultado?> _tcs = new();

    private Cliente? _cliente;
    private bool _formateandoAbono;
    private bool _cerrando;
    private List<TarifaDespachoComuna> _tarifasDespacho = [];

    public ReservarPedidoModal(
        IServiceProvider services,
        int cantidadItems,
        int totalPedido,
        Cliente? clienteInicial)
    {
        InitializeComponent();
        _services = services;
        _totalPedido = Math.Max(0, totalPedido);
        _cliente = clienteInicial;

        LblResumenCarrito.Text = $"{cantidadItems} ítem(s) · Total {MonedaHelper.Formatear(_totalPedido, conSigno: true)}";
        DpFechaEntrega.MinimumDate = DateTime.Today;
        DpFechaEntrega.Date = DateTime.Today.AddDays(1);

        _ = CargarTarifasDespachoAsync();
        ActualizarDatosCliente();
    }

    private async Task CargarTarifasDespachoAsync()
    {
        try
        {
            using var scope = _services.CreateScope();
            var cfgService = scope.ServiceProvider.GetRequiredService<ConfiguracionService>();
            var cfg = await cfgService.ObtenerConfiguracionAsync();
            _tarifasDespacho = DespachoHelper.DeserializarTarifas(cfg.TarifasDespachoJson);

            if (_tarifasDespacho.Count > 0)
            {
                PkrComunaDespacho.ItemsSource = _tarifasDespacho
                    .Select(t => t.Habilitada
                        ? (t.Costo == 0 ? $"{t.Comuna} (Gratis)" : $"{t.Comuna} ({MonedaHelper.Formatear(t.Costo, conSigno: true)})")
                        : $"{t.Comuna} (Deshabilitada)")
                    .ToList();
                PkrComunaDespacho.IsVisible = true;
                SeleccionarComunaDeCliente();
            }
        }
        catch { }
    }

    private void SeleccionarComunaDeCliente()
    {
        if (_tarifasDespacho.Count == 0 || string.IsNullOrWhiteSpace(_cliente?.Comuna))
            return;

        int idx = _tarifasDespacho.FindIndex(t => string.Equals(t.Comuna, _cliente.Comuna.Trim(), StringComparison.OrdinalIgnoreCase));
        if (idx >= 0)
            PkrComunaDespacho.SelectedIndex = idx;
    }

    private void OnComunaDespachoChanged(object? sender, EventArgs e)
    {
        int idx = PkrComunaDespacho.SelectedIndex;
        if (idx < 0 || idx >= _tarifasDespacho.Count)
        {
            LblTarifaDespacho.IsVisible = false;
            return;
        }

        var t = _tarifasDespacho[idx];
        LblTarifaDespacho.IsVisible = SwRequiereDespacho.IsToggled;
        if (!t.Habilitada)
        {
            LblTarifaDespacho.Text = $"Despacho deshabilitado para {t.Comuna}";
            LblTarifaDespacho.TextColor = Color.FromArgb("#EF4444");
        }
        else if (t.Costo == 0)
        {
            LblTarifaDespacho.Text = $"Despacho en {t.Comuna}: GRATIS ($ 0)";
            LblTarifaDespacho.TextColor = Color.FromArgb("#10B981");
        }
        else
        {
            LblTarifaDespacho.Text = $"Tarifa despacho {t.Comuna}: {MonedaHelper.Formatear(t.Costo, conSigno: true)}";
            LblTarifaDespacho.TextColor = Color.FromArgb("#7C3AED");
        }
    }

    public Task<ReservarPedidoResultado?> EsperarResultadoAsync() => _tcs.Task;

    protected override bool OnBackButtonPressed()
    {
        CerrarConResultado(null);
        return true;
    }

    private void ActualizarDatosCliente()
    {
        if (_cliente is null)
        {
            LblClientePedido.Text = "Consumidor Final";
            TxtTelefono.Text = string.Empty;
            TxtDireccionDespacho.Text = string.Empty;
            return;
        }

        LblClientePedido.Text = $"{_cliente.Nombre} ({_cliente.Rut})";
        TxtTelefono.Text = _cliente.Telefono ?? string.Empty;
        TxtDireccionDespacho.Text = string.IsNullOrWhiteSpace(_cliente.Direccion)
            ? string.Empty
            : (string.IsNullOrWhiteSpace(_cliente.Comuna)
                ? _cliente.Direccion
                : $"{_cliente.Direccion}, {_cliente.Comuna}");
        SeleccionarComunaDeCliente();
    }

    private async void OnElegirClienteClicked(object? sender, EventArgs e)
    {
        var modal = new SeleccionarClienteModal(_services, permitirConsumidorFinal: true);
        var pagina = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
        await pagina.Navigation.PushModalAsync(modal);
        var res = await modal.EsperarResultadoAsync();
        if (res is null)
            return;

        _cliente = res.EsConsumidorFinal ? null : res.Cliente;
        ActualizarDatosCliente();
    }

    private void OnRequiereDespachoToggled(object? sender, ToggledEventArgs e)
    {
        TxtDireccionDespacho.IsEnabled = e.Value;
        PkrComunaDespacho.IsEnabled = e.Value;
        OnComunaDespachoChanged(PkrComunaDespacho, EventArgs.Empty);
    }

    private void OnAbonoChanged(object? sender, TextChangedEventArgs e)
    {
        if (_formateandoAbono || sender is not Entry entry)
            return;

        _formateandoAbono = true;
        try
        {
            string actual = entry.Text ?? string.Empty;
            if (string.IsNullOrWhiteSpace(actual))
            {
                entry.Text = string.Empty;
                return;
            }

            int valor = Math.Min(MonedaHelper.LimpiarEntero(actual), _totalPedido);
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
            _formateandoAbono = false;
        }
    }

    private void OnConfirmarClicked(object? sender, EventArgs e)
    {
        int abono = MonedaHelper.LimpiarEntero(TxtAbono.Text);
        DateTime fechaEntrega = (DpFechaEntrega.Date ?? DateTime.Today.AddDays(1)).Date;

        CerrarConResultado(new ReservarPedidoResultado(
            Cliente: _cliente,
            FechaEntrega: fechaEntrega,
            RequiereDespacho: SwRequiereDespacho.IsToggled,
            DireccionDespacho: TxtDireccionDespacho.Text ?? string.Empty,
            TelefonoContacto: TxtTelefono.Text ?? string.Empty,
            Abono: abono,
            Observacion: TxtObservacion.Text ?? string.Empty));
    }

    private void OnCancelarClicked(object? sender, EventArgs e)
    {
        CerrarConResultado(null);
    }

    private async void CerrarConResultado(ReservarPedidoResultado? resultado)
    {
        if (_cerrando)
            return;
        _cerrando = true;

        _tcs.TrySetResult(resultado);
        var pagina = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
        await pagina.Navigation.PopModalAsync();
    }
}
