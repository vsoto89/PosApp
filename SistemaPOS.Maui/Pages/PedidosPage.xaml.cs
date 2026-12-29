using SistemaPOS.Core.Helpers;
using SistemaPOS.Core.Models;
using SistemaPOS.Core.Services;

namespace SistemaPOS.Maui.Pages;

public partial class PedidosPage : ContentPage
{
    private sealed record PedidoVm(Pedido Origen)
    {
        public int PedidoID => Origen.PedidoID;
        public string NroTexto => $"#{Origen.NroPedido:0000}";
        public string Estado => Origen.Estado;

        public string ClienteTexto => string.IsNullOrWhiteSpace(Origen.ClienteRut)
            ? Origen.ClienteNombre
            : $"{Origen.ClienteNombre} ({Origen.ClienteRut})";

        public string SubtituloTexto
        {
            get
            {
                string desp = Origen.RequiereDespacho ? "Despacho" : "Retiro en local";
                return $"{desp} · Entrega {Origen.FechaEntrega:dd/MM/yyyy} · {Origen.Detalles.Count} ítem(s)";
            }
        }

        public string SaldoTexto => MonedaHelper.Formatear(Origen.SaldoPendiente, conSigno: true);

        public Color EstadoBg => Origen.Estado switch
        {
            "Listo" => Color.FromArgb("#DBEAFE"),
            "EnPreparacion" => Color.FromArgb("#FEF3C7"),
            "Despachado" => Color.FromArgb("#EDE9FE"),
            "Facturado" => Color.FromArgb("#DCFCE7"),
            "Cancelado" => Color.FromArgb("#FEE2E2"),
            _ => Color.FromArgb("#F1F5F9")
        };

        public Color EstadoTextColor => Origen.Estado switch
        {
            "Listo" => Color.FromArgb("#1D4ED8"),
            "EnPreparacion" => Color.FromArgb("#B45309"),
            "Despachado" => Color.FromArgb("#6D28D9"),
            "Facturado" => Color.FromArgb("#166534"),
            "Cancelado" => Color.FromArgb("#B91C1C"),
            _ => Color.FromArgb("#334155")
        };
    }

    private readonly Usuario? _usuarioActual;
    private readonly IServiceProvider? _services;
    private Pedido? _pedidoSeleccionado;
    private bool _cargando;

    public PedidosPage(Usuario? usuario = null)
    {
        _usuarioActual = usuario;
        _services = Application.Current?.Handler?.MauiContext?.Services
            ?? IPlatformApplication.Current?.Services;

        InitializeComponent();
        PkrEstado.ItemsSource = new List<string>
        {
            "Activos", "Pendiente", "EnPreparacion", "Listo", "Despachado", "Facturado", "Cancelado", "Todos"
        };
        PkrEstado.SelectedIndex = 0;
    }

    public async Task CargarDatosAsync()
    {
        if (_services is null || _cargando)
            return;

        _cargando = true;
        try
        {
            using var scope = _services.CreateScope();
            var pedidoService = scope.ServiceProvider.GetRequiredService<PedidoService>();

            var kpis = await pedidoService.ObtenerKpisAsync();
            LblKpiActivos.Text = kpis.Activos.ToString();
            LblKpiHoy.Text = kpis.ParaHoy.ToString();
            LblKpiDespacho.Text = kpis.ConDespacho.ToString();
            LblKpiSaldo.Text = MonedaHelper.Formatear(kpis.TotalComprometido, conSigno: true);

            string filtro = PkrEstado.SelectedItem?.ToString() ?? "Activos";
            var pedidos = await pedidoService.ObtenerPedidosAsync(filtro, TxtBuscar.Text);
            var vms = pedidos.Select(p => new PedidoVm(p)).ToList();
            LstPedidos.ItemsSource = vms;

            if (_pedidoSeleccionado is not null)
            {
                var act = vms.FirstOrDefault(x => x.PedidoID == _pedidoSeleccionado.PedidoID);
                if (act is not null)
                {
                    LstPedidos.SelectedItem = act;
                    MostrarDetalle(act.Origen);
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
            await pagina.DisplayAlertAsync("Pedidos", $"No se pudieron cargar los pedidos: {ex.Message}", "Aceptar");
        }
        finally
        {
            _cargando = false;
        }
    }

    private void OnBuscarTextChanged(object? sender, TextChangedEventArgs e) => _ = CargarDatosAsync();
    private void OnEstadoChanged(object? sender, EventArgs e) => _ = CargarDatosAsync();
    private void OnActualizarClicked(object? sender, EventArgs e) => _ = CargarDatosAsync();

    private void OnPedidoSeleccionadoChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not PedidoVm vm)
            return;

        MostrarDetalle(vm.Origen);
    }

    private void MostrarDetalle(Pedido p)
    {
        _pedidoSeleccionado = p;
        LblSinSeleccion.IsVisible = false;
        PanelDetalle.IsVisible = true;

        LblDetCliente.Text = string.IsNullOrWhiteSpace(p.ClienteRut)
            ? $"Pedido #{p.NroPedido:0000} · {p.ClienteNombre}"
            : $"Pedido #{p.NroPedido:0000} · {p.ClienteNombre} ({p.ClienteRut})";

        string tel = string.IsNullOrWhiteSpace(p.TelefonoContacto) ? "Sin teléfono" : p.TelefonoContacto;
        LblDetEntrega.Text = $"Entrega: {p.FechaEntrega:dd/MM/yyyy} · Tel: {tel} · Estado: {p.Estado}";

        LblDetDireccion.Text = p.RequiereDespacho
            ? $"Despacho: {(string.IsNullOrWhiteSpace(p.DireccionDespacho) ? "Dirección por confirmar" : p.DireccionDespacho)}"
            : "Retiro en local";

        LblDetObservacion.IsVisible = !string.IsNullOrWhiteSpace(p.Observacion);
        LblDetObservacion.Text = $"Obs: {p.Observacion}";

        LblDetTotal.Text = MonedaHelper.Formatear(p.Total, conSigno: true);
        LblDetAbono.Text = MonedaHelper.Formatear(p.Abono, conSigno: true);
        LblDetSaldo.Text = MonedaHelper.Formatear(p.SaldoPendiente, conSigno: true);

        bool editable = p.Estado is "Pendiente" or "EnPreparacion" or "Listo";
        PanelAcciones.IsVisible = editable;

        RenderizarProductos(p.Detalles);
    }

    private void LimpiarDetalle()
    {
        _pedidoSeleccionado = null;
        PanelDetalle.IsVisible = false;
        LblSinSeleccion.IsVisible = true;
        ListaProductosContainer.Children.Clear();
    }

    private void RenderizarProductos(List<PedidoDetalle> detalles)
    {
        bool oscuro = Application.Current?.RequestedTheme == AppTheme.Dark;
        ListaProductosContainer.Children.Clear();

        foreach (var d in detalles)
        {
            var row = new Grid
            {
                ColumnDefinitions =
                [
                    new ColumnDefinition(GridLength.Auto),
                    new ColumnDefinition(GridLength.Star),
                    new ColumnDefinition(GridLength.Auto)
                ],
                ColumnSpacing = 8,
                Padding = new Thickness(6, 4)
            };

            row.Add(new Label
            {
                Text = $"{d.Cantidad} {d.Unidad}",
                FontSize = 12,
                FontAttributes = FontAttributes.Bold,
                TextColor = Color.FromArgb("#2563EB")
            }, 0, 0);

            row.Add(new Label
            {
                Text = d.NombreProducto,
                FontSize = 12,
                LineBreakMode = LineBreakMode.TailTruncation,
                TextColor = Color.FromArgb(oscuro ? "#F1F5F9" : "#0F172A")
            }, 1, 0);

            row.Add(new Label
            {
                Text = MonedaHelper.Formatear(d.SubTotal, conSigno: true),
                FontSize = 12,
                FontAttributes = FontAttributes.Bold,
                TextColor = Color.FromArgb(oscuro ? "#CBD5E1" : "#334155")
            }, 2, 0);

            ListaProductosContainer.Children.Add(row);
        }
    }

    private async void OnEnPreparacionClicked(object? sender, EventArgs e) => await CambiarEstadoActualAsync("EnPreparacion");
    private async void OnMarcarListoClicked(object? sender, EventArgs e) => await CambiarEstadoActualAsync("Listo");

    private async Task CambiarEstadoActualAsync(string estado)
    {
        if (_pedidoSeleccionado is null || _services is null)
            return;

        var pagina = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
        try
        {
            using var scope = _services.CreateScope();
            var pedidoService = scope.ServiceProvider.GetRequiredService<PedidoService>();
            await pedidoService.CambiarEstadoAsync(_pedidoSeleccionado.PedidoID, estado);
            await CargarDatosAsync();
        }
        catch (Exception ex)
        {
            await pagina.DisplayAlertAsync("Pedidos", ex.Message, "Aceptar");
        }
    }

    private async void OnEnviarACajaClicked(object? sender, EventArgs e)
    {
        if (_pedidoSeleccionado is null || _services is null)
            return;

        var pagina = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
        try
        {
            string operador = _usuarioActual?.NombreUsuario ?? _usuarioActual?.NombreCompleto ?? "Sistema";
            using var scope = _services.CreateScope();
            var pedidoService = scope.ServiceProvider.GetRequiredService<PedidoService>();
            var venta = await pedidoService.EnviarACajaAsync(_pedidoSeleccionado.PedidoID, operador);

            await CargarDatosAsync();
            await pagina.DisplayAlertAsync(
                "Enviado a Caja",
                $"Se generó el Ticket #{venta.NroTicket:000000} por {MonedaHelper.Formatear(venta.Total, conSigno: true)}.\nPuedes cobrarlo o emitir Factura/Guía desde Control de Caja.",
                "Aceptar");
        }
        catch (Exception ex)
        {
            await pagina.DisplayAlertAsync("Pedidos", ex.Message, "Aceptar");
        }
    }

    private async void OnEmitirGuiaDespachoClicked(object? sender, EventArgs e)
    {
        if (_pedidoSeleccionado is null || _services is null)
            return;

        var pagina = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
        try
        {
            string operador = _usuarioActual?.NombreUsuario ?? _usuarioActual?.NombreCompleto ?? "Sistema";
            using var scope = _services.CreateScope();
            var cajaService = scope.ServiceProvider.GetRequiredService<CajaService>();
            var pedidoService = scope.ServiceProvider.GetRequiredService<PedidoService>();
            var cfgService = scope.ServiceProvider.GetRequiredService<ConfiguracionService>();

            var turno = await cajaService.ObtenerTurnoAbiertoAsync(operador);
            var (guia, detalles) = await pedidoService.EmitirGuiaDespachoAsync(
                _pedidoSeleccionado.PedidoID,
                turno?.CajaTurnoID,
                operador);

            var config = await cfgService.ObtenerConfiguracionAsync();
            await CargarDatosAsync();
            await pagina.Navigation.PushModalAsync(new Modals.BoletaPreviewModal(config, guia, detalles));
        }
        catch (Exception ex)
        {
            await pagina.DisplayAlertAsync("Guía de Despacho", ex.Message, "Aceptar");
        }
    }

    private async void OnCancelarPedidoClicked(object? sender, EventArgs e)
    {
        if (_pedidoSeleccionado is null || _services is null)
            return;

        var pagina = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
        bool confirmar = await pagina.DisplayAlertAsync(
            "Cancelar Pedido",
            $"¿Seguro que deseas cancelar el Pedido #{_pedidoSeleccionado.NroPedido:0000}?\nLos productos reservados volverán al stock.",
            "Sí, cancelar",
            "No");

        if (!confirmar)
            return;

        await CambiarEstadoActualAsync("Cancelado");
    }
}
