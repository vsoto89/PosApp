using Microsoft.Extensions.DependencyInjection;
using SistemaPOS.Core.Helpers;
using SistemaPOS.Core.Models;
using SistemaPOS.Core.Services;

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
        try
        {
            var services = Application.Current?.Handler?.MauiContext?.Services
                ?? IPlatformApplication.Current?.Services;
            var scopeFactory = services?.GetService<IServiceScopeFactory>();

            ConfiguracionPos config = new();
            List<VentaDetalle> detalles = _venta.Detalles;

            if (scopeFactory is not null)
            {
                using var scope = scopeFactory.CreateScope();
                var cfgService = scope.ServiceProvider.GetRequiredService<ConfiguracionService>();
                config = await cfgService.ObtenerConfiguracionAsync();

                if (detalles.Count == 0 && _venta.VentaID > 0)
                {
                    var vs = scope.ServiceProvider.GetRequiredService<VentaService>();
                    detalles = await vs.ObtenerDetallesAsync(_venta.VentaID);
                }
            }

            await Navigation.PushModalAsync(new BoletaPreviewModal(config, _venta, detalles));
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Impresión", $"No se pudo abrir la vista previa: {ex.Message}", "Aceptar");
        }
    }

    private async void OnEntendidoClicked(object? sender, EventArgs e)
    {
        await Navigation.PopModalAsync();
    }
}
