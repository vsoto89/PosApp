using Microsoft.Extensions.DependencyInjection;
using SistemaPOS.Core.Helpers;
using SistemaPOS.Core.Models;
using SistemaPOS.Core.Services;

namespace SistemaPOS.Maui.Modals;

public partial class HistorialTicketsModal : ContentPage
{
    private readonly IServiceProvider _services;
    private bool _inicializando = true;
    private Venta? _ventaSeleccionada;

    public HistorialTicketsModal(
        IServiceProvider services,
        IEnumerable<string> vendedores,
        string? vendedorInicial = null)
    {
        _services = services;
        InitializeComponent();

        var listaVend = new List<string> { "Todos" };
        foreach (var v in vendedores)
        {
            if (!string.IsNullOrWhiteSpace(v) &&
                !listaVend.Contains(v.Trim(), StringComparer.OrdinalIgnoreCase))
            {
                listaVend.Add(v.Trim());
            }
        }

        PkrVendedor.ItemsSource = listaVend;
        int idxVend = !string.IsNullOrWhiteSpace(vendedorInicial)
            ? listaVend.FindIndex(v => string.Equals(v, vendedorInicial.Trim(), StringComparison.OrdinalIgnoreCase))
            : 0;
        PkrVendedor.SelectedIndex = idxVend >= 0 ? idxVend : 0;

        PkrEstado.ItemsSource = new List<string> { "Todos", "Emitido", "Pendiente", "Anulado" };
        PkrEstado.SelectedIndex = 0;

        DpFecha.Date = DateTime.Today;
        _inicializando = false;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await CargarTicketsAsync();
    }

    private async Task CargarTicketsAsync()
    {
        try
        {
            using var scope = _services.CreateScope();
            var ventaService = scope.ServiceProvider.GetRequiredService<VentaService>();

            string? vendedor = PkrVendedor.SelectedItem?.ToString();
            string? estado = PkrEstado.SelectedItem?.ToString();
            DateTime fecha = DpFecha.Date ?? DateTime.Today;
            string busqueda = (TxtBuscar.Text ?? string.Empty).Trim();

            var ventas = await ventaService.ObtenerTicketsVendedorAsync(vendedor, fecha, estado, busqueda);
            var lista = ventas.Select(v => new HistorialTicketVm(v)).ToList();

            CvTickets.ItemsSource = lista;
            CvDetalles.ItemsSource = null;
            _ventaSeleccionada = null;
            BtnReimprimir.IsEnabled = false;

            int emitidos = ventas.Count(v => v.Estado == "Emitido");
            int anulados = ventas.Count(v => v.Estado == "Anulado");
            int pendientes = ventas.Count(v => v.Estado == "Pendiente");
            LblResumen.Text = $"{lista.Count} ticket(s)  •  Emitidos: {emitidos}  •  Pendientes: {pendientes}  •  Anulados: {anulados}";
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Error", $"No se pudo cargar el historial:\n{ex.Message}", "Aceptar");
        }
    }

    private async void OnFiltroChanged(object? sender, EventArgs e)
    {
        if (!_inicializando)
            await CargarTicketsAsync();
    }

    private async void OnFechaChanged(object? sender, DateChangedEventArgs e)
    {
        if (!_inicializando)
            await CargarTicketsAsync();
    }

    private async void OnRecargarClicked(object? sender, EventArgs e) => await CargarTicketsAsync();

    private async void OnTicketSeleccionadoChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not HistorialTicketVm vm)
        {
            CvDetalles.ItemsSource = null;
            _ventaSeleccionada = null;
            BtnReimprimir.IsEnabled = false;
            return;
        }

        _ventaSeleccionada = vm.Origen;
        BtnReimprimir.IsEnabled = true;

        try
        {
            using var scope = _services.CreateScope();
            var ventaService = scope.ServiceProvider.GetRequiredService<VentaService>();
            var detalles = await ventaService.ObtenerDetallesAsync(vm.VentaID);
            CvDetalles.ItemsSource = detalles.Select(d => new DetalleVm(d)).ToList();
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Error", $"No se pudo cargar el detalle:\n{ex.Message}", "Aceptar");
        }
    }

    private async void OnReimprimirClicked(object? sender, EventArgs e)
    {
        if (_ventaSeleccionada is null)
            return;

        try
        {
            using var scope = _services.CreateScope();
            var cfgService = scope.ServiceProvider.GetRequiredService<ConfiguracionService>();
            var ventaService = scope.ServiceProvider.GetRequiredService<VentaService>();

            var config = await cfgService.ObtenerConfiguracionAsync();
            var detalles = await ventaService.ObtenerDetallesAsync(_ventaSeleccionada.VentaID);

            await Navigation.PushModalAsync(new BoletaPreviewModal(config, _ventaSeleccionada, detalles));
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Reimpresión", $"No se pudo abrir la vista previa: {ex.Message}", "Aceptar");
        }
    }

    private async void OnCerrarClicked(object? sender, EventArgs e) => await Navigation.PopModalAsync();

    private sealed class HistorialTicketVm
    {
        public Venta Origen { get; }
        public int VentaID { get; }
        public string NroTicketTexto { get; }
        public string ClienteTexto { get; }
        public string SubtituloTexto { get; }
        public string TotalFormateado { get; }
        public string EstadoTexto { get; }
        public Color ColorFondoEstado { get; }
        public Color ColorTextoEstado { get; }

        public HistorialTicketVm(Venta v)
        {
            Origen = v;
            VentaID = v.VentaID;
            NroTicketTexto = $"#{v.NroTicket:D6}";
            ClienteTexto = v.ClienteNombre;
            string doc = v.Estado == "Emitido" ? $"{v.Documento} #{v.NroDTE}" : v.Documento;
            SubtituloTexto = $"{v.FecDoc:HH:mm}  •  {v.Vendedor}  •  {doc}";
            TotalFormateado = MonedaHelper.Formatear(v.Total, conSigno: true);

            bool oscuro = Application.Current?.RequestedTheme == AppTheme.Dark;

            switch (v.Estado)
            {
                case "Emitido":
                    EstadoTexto = "EMITIDO";
                    ColorFondoEstado = Color.FromArgb(oscuro ? "#14532D" : "#DCFCE7");
                    ColorTextoEstado = Color.FromArgb(oscuro ? "#4ADE80" : "#15803D");
                    break;
                case "Anulado":
                    EstadoTexto = "ANULADO";
                    ColorFondoEstado = Color.FromArgb(oscuro ? "#450A0A" : "#FEE2E2");
                    ColorTextoEstado = Color.FromArgb(oscuro ? "#FCA5A5" : "#B91C1C");
                    break;
                default:
                    EstadoTexto = "PENDIENTE";
                    ColorFondoEstado = Color.FromArgb(oscuro ? "#451A03" : "#FEF3C7");
                    ColorTextoEstado = Color.FromArgb(oscuro ? "#FCD34D" : "#B45309");
                    break;
            }
        }
    }

    private sealed class DetalleVm(VentaDetalle d)
    {
        public string NombreProducto => d.NombreProducto;
        public string CantidadTexto => d.Unidad == "gr" ? $"{d.Cantidad}g" : $"{d.Cantidad}x";
        public string SubTotalFormateado => MonedaHelper.Formatear(d.SubTotal, conSigno: true);
    }
}
