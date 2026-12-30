using SistemaPOS.Core.Helpers;
using SistemaPOS.Core.Models;

namespace SistemaPOS.Maui.Modals;

public partial class AbonoPedidoModal : ContentPage
{
    private readonly Pedido _pedido;
    private readonly TaskCompletionSource<int?> _tcs = new();
    private bool _formateando;

    public AbonoPedidoModal(Pedido pedido)
    {
        _pedido = pedido;
        InitializeComponent();

        LblResumenPedido.Text = $"Pedido #{pedido.NroPedido:0000} · {pedido.ClienteNombre}";
        LblSaldos.Text = $"Total: {MonedaHelper.Formatear(pedido.Total, conSigno: true)}  |  Abonado: {MonedaHelper.Formatear(pedido.Abono, conSigno: true)}  |  Saldo: {MonedaHelper.Formatear(pedido.SaldoPendiente, conSigno: true)}";
    }

    public Task<int?> EsperarResultadoAsync() => _tcs.Task;

    protected override bool OnBackButtonPressed()
    {
        _tcs.TrySetResult(null);
        return base.OnBackButtonPressed();
    }

    private void OnMontoChanged(object? sender, TextChangedEventArgs e)
    {
        if (_formateando)
            return;

        _formateando = true;
        int valor = MonedaHelper.LimpiarEntero(e.NewTextValue);
        TxtMonto.Text = valor > 0 ? MonedaHelper.Formatear(valor, conSigno: false) : string.Empty;
        TxtMonto.CursorPosition = TxtMonto.Text?.Length ?? 0;
        LblError.IsVisible = false;
        _formateando = false;
    }

    private void OnTodoSaldoClicked(object? sender, EventArgs e)
    {
        _formateando = true;
        TxtMonto.Text = _pedido.SaldoPendiente > 0
            ? MonedaHelper.Formatear(_pedido.SaldoPendiente, conSigno: false)
            : string.Empty;
        TxtMonto.CursorPosition = TxtMonto.Text?.Length ?? 0;
        LblError.IsVisible = false;
        _formateando = false;
    }

    private async void OnConfirmarClicked(object? sender, EventArgs e)
    {
        int monto = MonedaHelper.LimpiarEntero(TxtMonto.Text);
        if (monto <= 0)
        {
            LblError.Text = "Ingresa un monto mayor a $0.";
            LblError.IsVisible = true;
            return;
        }

        if (monto > _pedido.SaldoPendiente)
        {
            LblError.Text = $"El abono no puede superar el saldo pendiente ({MonedaHelper.Formatear(_pedido.SaldoPendiente, conSigno: true)}).";
            LblError.IsVisible = true;
            return;
        }

        _tcs.TrySetResult(monto);
        await Navigation.PopModalAsync();
    }

    private async void OnCancelarClicked(object? sender, EventArgs e)
    {
        _tcs.TrySetResult(null);
        await Navigation.PopModalAsync();
    }
}
