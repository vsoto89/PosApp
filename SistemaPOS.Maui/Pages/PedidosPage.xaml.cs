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

        public string SaldoTexto => Origen.Estado is "Pagado" or "Facturado" or "Despachado"
            ? MonedaHelper.Formatear(Origen.Total, conSigno: true)
            : MonedaHelper.Formatear(Origen.SaldoPendiente, conSigno: true);

        public Color EstadoBg => Origen.Estado switch
        {
            "Listo" => Color.FromArgb("#DBEAFE"),
            "EnCaja" => Color.FromArgb("#E0E7FF"),
            "EnPreparacion" => Color.FromArgb("#FEF3C7"),
            "Despachado" => Color.FromArgb("#EDE9FE"),
            "Facturado" or "Pagado" => Color.FromArgb("#DCFCE7"),
            "Cancelado" => Color.FromArgb("#FEE2E2"),
            _ => Color.FromArgb("#F1F5F9")
        };

        public Color EstadoTextColor => Origen.Estado switch
        {
            "Listo" => Color.FromArgb("#1D4ED8"),
            "EnCaja" => Color.FromArgb("#3730A3"),
            "EnPreparacion" => Color.FromArgb("#B45309"),
            "Despachado" => Color.FromArgb("#6D28D9"),
            "Facturado" or "Pagado" => Color.FromArgb("#166534"),
            "Cancelado" => Color.FromArgb("#B91C1C"),
            _ => Color.FromArgb("#334155")
        };
    }

    private const int TamanoPagina = 100;
    private readonly Usuario? _usuarioActual;
    private readonly IServiceProvider? _services;
    private Pedido? _pedidoSeleccionado;
    private int _limiteActual = TamanoPagina;
    private bool _cargando;

    public PedidosPage(Usuario? usuario = null)
    {
        _usuarioActual = usuario;
        _services = Application.Current?.Handler?.MauiContext?.Services
            ?? IPlatformApplication.Current?.Services;

        InitializeComponent();
        PkrEstado.ItemsSource = new List<string>
        {
            "Activos", "Pendiente", "EnPreparacion", "Listo", "EnCaja", "Despachado", "Pagado", "Facturado", "Cancelado", "Todos"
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
            bool paginar = !string.Equals(filtro, "Activos", StringComparison.OrdinalIgnoreCase);

            var pedidos = paginar
                ? await pedidoService.ObtenerPedidosAsync(filtro, TxtBuscar.Text, _limiteActual + 1)
                : await pedidoService.ObtenerPedidosAsync(filtro, TxtBuscar.Text);

            bool hayMas = paginar && pedidos.Count > _limiteActual;
            if (hayMas)
                pedidos = pedidos.Take(_limiteActual).ToList();

            var vms = pedidos.Select(p => new PedidoVm(p)).ToList();
            LstPedidos.ItemsSource = vms;
            LblContador.Text = $"Mostrando {vms.Count} pedido(s)";
            BtnCargarMas.IsVisible = hayMas;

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

    private void OnActualizarClicked(object? sender, EventArgs e) => _ = CargarDatosAsync();

    private void OnCargarMasClicked(object? sender, EventArgs e)
    {
        _limiteActual += TamanoPagina;
        _ = CargarDatosAsync();
    }

    private async void OnTicketsClicked(object? sender, EventArgs e)
    {
        if (_services is null)
            return;

        var pagina = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
        try
        {
            using var scope = _services.CreateScope();
            var usuarioService = scope.ServiceProvider.GetRequiredService<UsuarioService>();
            var usuarios = usuarioService.ObtenerUsuarios(estado: "Activos");
            var vendedores = usuarios
                .Select(u => string.IsNullOrWhiteSpace(u.NombreCompleto) ? u.NombreUsuario : u.NombreCompleto)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            await pagina.Navigation.PushModalAsync(new Modals.HistorialTicketsModal(_services, vendedores, "Todos"));
        }
        catch (Exception ex)
        {
            await pagina.DisplayAlertAsync("Tickets", $"No se pudo abrir el historial de tickets: {ex.Message}", "Aceptar");
        }
    }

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
        BtnAbonarPedido.IsVisible = editable && p.SaldoPendiente > 0;

        RenderizarProductos(p.Detalles);
        _ = CargarAbonosDetalleAsync(p.PedidoID);
    }

    private async Task CargarAbonosDetalleAsync(int pedidoId)
    {
        if (_services is null)
            return;

        try
        {
            using var scope = _services.CreateScope();
            var pedidoService = scope.ServiceProvider.GetRequiredService<PedidoService>();
            var abonos = await pedidoService.ObtenerAbonosPedidoAsync(pedidoId);

            if (_pedidoSeleccionado?.PedidoID != pedidoId)
                return;

            bool oscuro = Application.Current?.RequestedTheme == AppTheme.Dark;
            ListaAbonosContainer.Children.Clear();
            SeccionAbonos.IsVisible = abonos.Count > 0;

            foreach (var a in abonos)
            {
                var row = new Grid
                {
                    ColumnDefinitions =
                    [
                        new ColumnDefinition(GridLength.Star),
                        new ColumnDefinition(GridLength.Auto)
                    ],
                    ColumnSpacing = 8,
                    Padding = new Thickness(6, 3)
                };

                row.Add(new Label
                {
                    Text = $"#{a.NroTicket:000000} · {a.FecDoc:dd/MM HH:mm} · {a.MedioPago}",
                    FontSize = 11.5,
                    LineBreakMode = LineBreakMode.TailTruncation,
                    TextColor = Color.FromArgb(oscuro ? "#CBD5E1" : "#475569")
                }, 0, 0);

                row.Add(new Label
                {
                    Text = MonedaHelper.Formatear(a.Total, conSigno: true),
                    FontSize = 12,
                    FontAttributes = FontAttributes.Bold,
                    TextColor = Color.FromArgb("#10B981")
                }, 1, 0);

                ListaAbonosContainer.Children.Add(row);
            }
        }
        catch
        {
            SeccionAbonos.IsVisible = false;
        }
    }

    private void LimpiarDetalle()
    {
        _pedidoSeleccionado = null;
        PanelDetalle.IsVisible = false;
        LblSinSeleccion.IsVisible = true;
        ListaProductosContainer.Children.Clear();
        ListaAbonosContainer.Children.Clear();
        SeccionAbonos.IsVisible = false;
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

    private async void OnAbonarPedidoClicked(object? sender, EventArgs e)
    {
        if (_pedidoSeleccionado is null || _services is null)
            return;

        var pagina = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
        if (_pedidoSeleccionado.SaldoPendiente <= 0)
        {
            await pagina.DisplayAlertAsync("Abono", "Este pedido no tiene saldo pendiente.", "Aceptar");
            return;
        }

        var modalAbono = new Modals.AbonoPedidoModal(_pedidoSeleccionado);
        await pagina.Navigation.PushModalAsync(modalAbono);
        int? montoOpt = await modalAbono.EsperarResultadoAsync();
        if (montoOpt is not int monto || monto <= 0)
            return;

        try
        {
            string operador = _usuarioActual?.NombreUsuario ?? _usuarioActual?.NombreCompleto ?? "Sistema";
            using var scope = _services.CreateScope();
            var pedidoService = scope.ServiceProvider.GetRequiredService<PedidoService>();
            var venta = await pedidoService.EnviarAbonoACajaAsync(_pedidoSeleccionado.PedidoID, monto, operador);

            await CargarDatosAsync();
            await pagina.Navigation.PushModalAsync(new Modals.PreVentaModal(venta));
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
            await pagina.Navigation.PushModalAsync(new Modals.PreVentaModal(venta));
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
