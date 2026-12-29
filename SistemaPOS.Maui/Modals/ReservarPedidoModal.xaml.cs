using SistemaPOS.Core.Helpers;
using SistemaPOS.Core.Models;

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

        ActualizarDatosCliente();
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
            return;
        }

        LblClientePedido.Text = $"{_cliente.Nombre} ({_cliente.Rut})";
        if (string.IsNullOrWhiteSpace(TxtTelefono.Text) && !string.IsNullOrWhiteSpace(_cliente.Telefono))
            TxtTelefono.Text = _cliente.Telefono;

        if (string.IsNullOrWhiteSpace(TxtDireccionDespacho.Text) && !string.IsNullOrWhiteSpace(_cliente.Direccion))
        {
            TxtDireccionDespacho.Text = string.IsNullOrWhiteSpace(_cliente.Comuna)
                ? _cliente.Direccion
                : $"{_cliente.Direccion}, {_cliente.Comuna}";
        }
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
