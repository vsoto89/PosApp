using Microsoft.Extensions.DependencyInjection;
using SistemaPOS.Core.Helpers;
using SistemaPOS.Core.Models;
using SistemaPOS.Core.Services;

namespace SistemaPOS.Maui.Modals;

public partial class VentasEnEsperaModal : ContentPage
{
    private readonly IServiceProvider _services;
    private readonly string _vendedorActual;
    private readonly TaskCompletionSource<int?> _tcs = new();

    public VentasEnEsperaModal(IServiceProvider services, string vendedorActual)
    {
        _services = services;
        _vendedorActual = vendedorActual;
        InitializeComponent();
        LblSubtitulo.Text = $"Ventas pausadas de {vendedorActual} (disponibles en cualquier equipo)";
    }

    public Task<int?> EsperarResultadoAsync() => _tcs.Task;

    protected override bool OnBackButtonPressed()
    {
        _tcs.TrySetResult(null);
        return base.OnBackButtonPressed();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await CargarVentasAsync();
    }

    private async Task CargarVentasAsync()
    {
        try
        {
            using var scope = _services.CreateScope();
            var ventaService = scope.ServiceProvider.GetRequiredService<VentaService>();
            var ventas = await ventaService.ObtenerVentasEnEsperaAsync(_vendedorActual);

            CvVentasEspera.ItemsSource = ventas.Select(v => new VentaEsperaVm(v)).ToList();
            LblContador.Text = $"{ventas.Count} venta(s) en espera";
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Error", $"No se pudieron cargar las ventas en espera:\n{ex.Message}", "Aceptar");
        }
    }

    private async void OnReanudarClicked(object? sender, EventArgs e)
    {
        if (sender is Button btn && btn.CommandParameter is int ventaId)
        {
            _tcs.TrySetResult(ventaId);
            await Navigation.PopModalAsync();
        }
    }

    private async void OnDescartarClicked(object? sender, EventArgs e)
    {
        if (sender is not Button btn || btn.CommandParameter is not int ventaId)
            return;

        bool confirmar = await DisplayAlertAsync(
            "Descartar Venta",
            "¿Seguro que deseas descartar esta venta en espera?",
            "Sí, descartar",
            "Cancelar");

        if (!confirmar)
            return;

        try
        {
            using var scope = _services.CreateScope();
            var ventaService = scope.ServiceProvider.GetRequiredService<VentaService>();
            await ventaService.DescartarVentaEnEsperaAsync(ventaId);
            await CargarVentasAsync();
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Error", ex.Message, "Aceptar");
        }
    }

    private async void OnCerrarClicked(object? sender, EventArgs e)
    {
        _tcs.TrySetResult(null);
        await Navigation.PopModalAsync();
    }

    private sealed class VentaEsperaVm(Venta v)
    {
        public int VentaID => v.VentaID;
        public string ReferenciaTexto => v.ClienteNombre;
        public string SubtituloTexto => $"{v.FecDoc:HH:mm}  •  Vendedor: {v.Vendedor}";
        public string TotalFormateado => MonedaHelper.Formatear(v.Total, conSigno: true);
    }
}
