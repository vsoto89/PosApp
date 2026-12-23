using SistemaPOS.Core.Helpers;
using SistemaPOS.Core.Models;

namespace SistemaPOS.Maui.Modals;

public partial class PreVentaModal : ContentPage
{
    private readonly Venta _venta;

    public PreVentaModal(Venta venta)
    {
        _venta = venta;
        InitializeComponent();

        string nro = $"#{venta.NroTicket:D6}";
        LblNumeroTicket.Text = nro;
        LblVendedor.Text = venta.Vendedor;
        LblCliente.Text = venta.ClienteNombre;
        LblTotalPagar.Text = MonedaHelper.Formatear(venta.Total, conSigno: true);
        LblInstruccion.Text = $"Entregue el ticket al cliente para pagar en CAJA con el número {nro}.";
    }

    private async void OnReimprimirClicked(object? sender, EventArgs e)
    {
        await DisplayAlertAsync(
            "Impresión Térmica",
            $"Reimpresión de Ticket #{_venta.NroTicket:D6} pendiente de conectar con servicio de impresora.",
            "Entendido");
    }

    private async void OnEntendidoClicked(object? sender, EventArgs e)
    {
        await Navigation.PopModalAsync();
    }
}
