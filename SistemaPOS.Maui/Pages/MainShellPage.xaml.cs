using SistemaPOS.Core.Models;
using SistemaPOS.Core.Services;
using SistemaPOS.Maui.Modals;
using Microsoft.Maui.Storage;

namespace SistemaPOS.Maui.Pages;

public partial class MainShellPage : ContentPage
{
    private readonly Usuario? _usuarioActual;
    private bool _menuColapsado;

    private CajaPage? _cajaPage;
    private VentaPage? _ventaPage;
    private LibroVentasPage? _libroVentasPage;
    private LibroComprasPage? _libroComprasPage;
    private FoliosPage? _foliosPage;
    private ComprasPage? _comprasPage;
    private ReportesPage? _reportesPage;
    private ConfiguracionPage? _configuracionPage;
    private ClientesPage? _clientesPage;
    private CuentasPorCobrarPage? _cuentasPorCobrarPage;
    private PedidosPage? _pedidosPage;
    private ProductosPage? _productosPage;
    private UsuariosPage? _usuariosPage;

    public MainShellPage(Usuario? usuario = null)
    {
        _usuarioActual = usuario;
        InitializeComponent();
        ConfigurarVistasMenu();
        _itemActivo = ItemNavCaja;
        AplicarEstadoMenuLateral();
        CargarPreferenciaTema();

        ConfigurarCabeceraUsuario();
        AplicarPermisosPorRol();
        AbrirPrimeraVistaPermitida();
    }

    private void CargarPreferenciaTema()
    {
        var modo = Helpers.TemaHelper.ObtenerTemaGuardado();
        Helpers.TemaHelper.AplicarYGuardar(modo);
        Helpers.TemaHelper.ActualizarBotones(modo, BtnTemaSistema, BtnTemaClaro, BtnTemaOscuro, esBarraLateral: true);
    }

    private void OnTemaSistemaClicked(object? sender, EventArgs e) => SeleccionarTema(Helpers.ModoTemaApp.Sistema);
    private void OnTemaClaroClicked(object? sender, EventArgs e) => SeleccionarTema(Helpers.ModoTemaApp.Claro);
    private void OnTemaOscuroClicked(object? sender, EventArgs e) => SeleccionarTema(Helpers.ModoTemaApp.Oscuro);

    private void SeleccionarTema(Helpers.ModoTemaApp modo)
    {
        Helpers.TemaHelper.AplicarYGuardar(modo);
        Helpers.TemaHelper.ActualizarBotones(modo, BtnTemaSistema, BtnTemaClaro, BtnTemaOscuro, esBarraLateral: true);
    }

    private void ConfigurarCabeceraUsuario()
    {
        string nombre = string.IsNullOrWhiteSpace(_usuarioActual?.NombreCompleto)
            ? (_usuarioActual?.NombreUsuario ?? "Usuario")
            : _usuarioActual.NombreCompleto;

        string rol = string.IsNullOrWhiteSpace(_usuarioActual?.Rol)
            ? "Administrador"
            : _usuarioActual.Rol;

        LblSesionActiva.Text = $"Sesión Activa: {nombre} ({rol})";
    }

    private void AplicarPermisosPorRol()
    {
        var vistas = SistemaPOS.Core.Services.UsuarioService.ObtenerVistasPermitidas(_usuarioActual);

        ItemNavCaja.IsVisible = vistas.Contains("CAJA");
        ItemNavVentas.IsVisible = vistas.Contains("VENTAS");
        ItemNavLibroVentas.IsVisible = vistas.Contains("LIBRO_VENTAS");
        ItemNavLibroCompras.IsVisible = vistas.Contains("LIBRO_COMPRAS");
        ItemNavFolios.IsVisible = vistas.Contains("FOLIOS");
        ItemNavCompras.IsVisible = vistas.Contains("COMPRAS");
        ItemNavClientes.IsVisible = vistas.Contains("CLIENTES");
        ItemNavCobrar.IsVisible = vistas.Contains("COBRAR");
        ItemNavPedidos.IsVisible = vistas.Contains("PEDIDOS");
        ItemNavProductos.IsVisible = vistas.Contains("PRODUCTOS");
        ItemNavUsuarios.IsVisible = vistas.Contains("USUARIOS");
        ItemNavReportes.IsVisible = vistas.Contains("REPORTES");
        ItemNavConfiguracion.IsVisible = vistas.Contains("CONFIGURACION");
    }

    private async void OnNavegarUsuariosClicked(object? sender, EventArgs e)
    {
        if (ReferenceEquals(_itemActivo, ItemNavUsuarios) && ContentArea.Content is not null)
            return;

        ResaltarBoton(ItemNavUsuarios);
        LblTituloVista.Text = "Gestión de Usuarios y Permisos";
        await Task.Yield();

        _usuariosPage ??= new UsuariosPage(_usuarioActual);
        ContentArea.Content = _usuariosPage.Content;
    }

    private void OnToggleMenuClicked(object? sender, EventArgs e)
    {
        _menuColapsado = !_menuColapsado;
        AplicarEstadoMenuLateral();
    }

    private void AplicarEstadoMenuLateral()
    {
        if (ColMenuLateral is not null)
        {
            ColMenuLateral.Width = _menuColapsado ? new GridLength(0) : new GridLength(245);
        }

        if (PanelMenuLateral is not null)
        {
            PanelMenuLateral.IsVisible = !_menuColapsado;
        }

        if (BtnToggleMenu is not null)
        {
            BtnToggleMenu.Text = _menuColapsado ? "☰" : "◀";
            BtnToggleMenu.BackgroundColor = _menuColapsado
                ? Color.FromArgb("#1D4ED8")
                : Color.FromArgb("#1B357F");
        }
    }

    private async void AbrirControlDeCaja()
    {
        var vistasPermitidas = SistemaPOS.Core.Services.UsuarioService.ObtenerVistasPermitidas(_usuarioActual);
        if (!vistasPermitidas.Contains("CAJA"))
        {
            AbrirPrimeraVistaPermitida();
            return;
        }

        if (ReferenceEquals(_itemActivo, ItemNavCaja) && ContentArea.Content is not null)
            return;

        ResaltarBoton(ItemNavCaja);
        LblTituloVista.Text = "Apertura y Cierre de Caja";
        await Task.Yield();

        if (_cajaPage is null)
        {
            _cajaPage = new CajaPage(_usuarioActual);
            _cajaPage.AbrirCajaSolicitada += AbrirModalDeCajaAsync;
            _cajaPage.ExtenderTurnoSolicitada += AbrirModalExtensionTurnoAsync;
            _cajaPage.CerrarCajaSolicitada += AbrirModalCerrarCajaAsync;
        }

        ContentArea.Content = _cajaPage.Content;
        await _cajaPage.CargarEstadoCajaDesdeDbAsync();
    }

    private INavigation? ObtenerNavegacionModal()
    {
        return Navigation?.ModalStack is not null
            ? Navigation
            : Application.Current?.Windows.FirstOrDefault()?.Page?.Navigation;
    }

    private async Task<bool> AbrirModalExtensionTurnoAsync(SistemaPOS.Core.Models.CajaTurno turno)
    {
        var nav = ObtenerNavegacionModal();
        if (nav is null)
        {
            await DisplayAlertAsync("Navegación", "No hay pila de navegación disponible.", "Aceptar");
            return false;
        }

        var modal = new ExtenderTurnoModal(turno);
        await nav.PushModalAsync(modal);
        return await modal.ResultadoAsync;
    }

    private async Task<ResultadoCierreCaja?> AbrirModalCerrarCajaAsync(SistemaPOS.Core.Models.CajaTurno turno)
    {
        var nav = ObtenerNavegacionModal();
        if (nav is null)
        {
            await DisplayAlertAsync("Navegación", "No hay pila de navegación disponible.", "Aceptar");
            return null;
        }

        var modal = new CerrarCajaModal(turno);
        await nav.PushModalAsync(modal);
        return await modal.ResultadoAsync;
    }

    private async Task<int?> AbrirModalDeCajaAsync()
    {
        var nav = Navigation?.ModalStack is not null
            ? Navigation
            : Application.Current?.Windows.FirstOrDefault()?.Page?.Navigation;

        if (nav is null)
        {
            await DisplayAlertAsync("Navegación", "No hay pila de navegación disponible.", "Aceptar");
            return null;
        }

        int? montoSugerido = null;
        var services = Application.Current?.Handler?.MauiContext?.Services
            ?? IPlatformApplication.Current?.Services;

        if (services is not null)
        {
            using var scope = services.CreateScope();
            var cajaService = scope.ServiceProvider.GetRequiredService<CajaService>();
            var ultimoCierre = await cajaService.ObtenerUltimoCierreEfectivoAsync();
            montoSugerido = ultimoCierre?.MontoEfectivoReal;
        }

        var modal = new Modals.AbrirCajaModal(_usuarioActual, montoSugerido);
        await nav.PushModalAsync(modal);
        return await modal.ResultadoAsync;
    }

    private void OnNavegarCajaClicked(object? sender, EventArgs e)
    {
        AbrirControlDeCaja();
    }

    private void OnNavegarVentasClicked(object? sender, EventArgs e)
    {
        AbrirPuntoDeVenta();
    }

    private void OnNavegarProductosClicked(object? sender, EventArgs e)
    {
        AbrirProductos();
    }

    private async void AbrirPuntoDeVenta()
    {
        if (ReferenceEquals(_itemActivo, ItemNavVentas) && ContentArea.Content is not null)
            return;

        ResaltarBoton(ItemNavVentas);
        LblTituloVista.Text = "Punto de Venta DTE";
        await Task.Yield();

        _ventaPage ??= new VentaPage(_usuarioActual);
        ContentArea.Content = _ventaPage.Content;
        await _ventaPage.CargarCatalogoAsync();
    }

    private async void AbrirProductos()
    {
        if (ReferenceEquals(_itemActivo, ItemNavProductos) && ContentArea.Content is not null)
            return;

        ResaltarBoton(ItemNavProductos);
        LblTituloVista.Text = "Gestión de Productos";
        await Task.Yield();

        _productosPage ??= new ProductosPage(_usuarioActual);
        ContentArea.Content = _productosPage.Content;
        await _productosPage.CargarDatosAsync();
    }

    private void OnNavegarLibroVentasClicked(object? sender, EventArgs e)
    {
        AbrirLibroVentas();
    }

    private async void AbrirLibroVentas()
    {
        if (ReferenceEquals(_itemActivo, ItemNavLibroVentas) && ContentArea.Content is not null)
            return;

        ResaltarBoton(ItemNavLibroVentas);
        LblTituloVista.Text = "Libro de Ventas LVE";
        await Task.Yield();

        _libroVentasPage ??= new LibroVentasPage(_usuarioActual);
        ContentArea.Content = _libroVentasPage.Content;
        await _libroVentasPage.CargarDatosAsync();
    }

    private void OnNavegarLibroComprasClicked(object? sender, EventArgs e)
    {
        AbrirLibroCompras();
    }

    private async void AbrirLibroCompras()
    {
        if (ReferenceEquals(_itemActivo, ItemNavLibroCompras) && ContentArea.Content is not null)
            return;

        ResaltarBoton(ItemNavLibroCompras);
        LblTituloVista.Text = "Libro de Compras SII";
        await Task.Yield();

        _libroComprasPage ??= new LibroComprasPage(_usuarioActual);
        ContentArea.Content = _libroComprasPage.Content;
        await _libroComprasPage.CargarDatosAsync();
    }

    private void OnNavegarFoliosClicked(object? sender, EventArgs e)
    {
        AbrirControlFolios();
    }

    private async void AbrirControlFolios()
    {
        if (ReferenceEquals(_itemActivo, ItemNavFolios) && ContentArea.Content is not null)
            return;

        ResaltarBoton(ItemNavFolios);
        LblTituloVista.Text = "Control de Folios SII (CAF)";
        await Task.Yield();

        _foliosPage ??= new FoliosPage(_usuarioActual);
        ContentArea.Content = _foliosPage.Content;
        await _foliosPage.CargarDatosAsync();
    }

    private void OnNavegarComprasClicked(object? sender, EventArgs e)
    {
        AbrirRecepcionCompras();
    }

    private async void AbrirRecepcionCompras()
    {
        if (ReferenceEquals(_itemActivo, ItemNavCompras) && ContentArea.Content is not null)
            return;

        ResaltarBoton(ItemNavCompras);
        LblTituloVista.Text = "Recepción de Compras";
        await Task.Yield();

        _comprasPage ??= new ComprasPage(_usuarioActual);
        ContentArea.Content = _comprasPage.Content;
        await _comprasPage.CargarDatosAsync();
    }

    private void OnNavegarReportesClicked(object? sender, EventArgs e)
    {
        AbrirReportes();
    }

    private async void AbrirReportes()
    {
        if (ReferenceEquals(_itemActivo, ItemNavReportes) && ContentArea.Content is not null)
            return;

        ResaltarBoton(ItemNavReportes);
        LblTituloVista.Text = "Reportes y Analítica";
        await Task.Yield();

        _reportesPage ??= new ReportesPage(_usuarioActual);
        ContentArea.Content = _reportesPage.Content;
        await _reportesPage.CargarDatosAsync();
    }

    private void OnNavegarConfiguracionClicked(object? sender, EventArgs e)
    {
        AbrirConfiguracion();
    }

    private async void AbrirConfiguracion()
    {
        if (ReferenceEquals(_itemActivo, ItemNavConfiguracion) && ContentArea.Content is not null)
            return;

        ResaltarBoton(ItemNavConfiguracion);
        LblTituloVista.Text = "Configuración del Sistema";
        await Task.Yield();

        _configuracionPage ??= new ConfiguracionPage(_usuarioActual);
        ContentArea.Content = _configuracionPage.Content;
        await _configuracionPage.CargarDatosAsync();
    }

    private void OnNavegarClientesClicked(object? sender, EventArgs e)
    {
        AbrirClientes();
    }

    private async void AbrirClientes()
    {
        if (ReferenceEquals(_itemActivo, ItemNavClientes) && ContentArea.Content is not null)
            return;

        ResaltarBoton(ItemNavClientes);
        LblTituloVista.Text = "Gestión de Clientes";
        await Task.Yield();

        _clientesPage ??= new ClientesPage(_usuarioActual);
        ContentArea.Content = _clientesPage.Content;
        await _clientesPage.CargarDatosAsync();
    }

    private void OnNavegarCuentasPorCobrarClicked(object? sender, EventArgs e)
    {
        AbrirCuentasPorCobrar();
    }

    private async void AbrirCuentasPorCobrar()
    {
        if (ReferenceEquals(_itemActivo, ItemNavCobrar) && ContentArea.Content is not null)
            return;

        ResaltarBoton(ItemNavCobrar);
        LblTituloVista.Text = "Cuentas por Cobrar";
        await Task.Yield();

        _cuentasPorCobrarPage ??= new CuentasPorCobrarPage(_usuarioActual);
        ContentArea.Content = _cuentasPorCobrarPage.Content;
        await _cuentasPorCobrarPage.CargarDatosAsync();
    }

    private void OnNavegarPedidosClicked(object? sender, EventArgs e)
    {
        AbrirPedidos();
    }

    private async void AbrirPedidos()
    {
        if (ReferenceEquals(_itemActivo, ItemNavPedidos) && ContentArea.Content is not null)
            return;

        ResaltarBoton(ItemNavPedidos);
        LblTituloVista.Text = "Pedidos / Reservas";
        await Task.Yield();

        _pedidosPage ??= new PedidosPage(_usuarioActual);
        ContentArea.Content = _pedidosPage.Content;
        await _pedidosPage.CargarDatosAsync();
    }

    private async void OnNavegarSeccionClicked(object? sender, EventArgs e)
    {
        string titulo = "Sección";
        if (sender is Border border && border.Content is HorizontalStackLayout stack)
        {
            var labels = stack.Children.OfType<Label>().ToList();
            var iconoLabel = labels.FirstOrDefault(l => l.FontFamily == "MaterialIcons");
            if (iconoLabel is not null && !string.IsNullOrWhiteSpace(iconoLabel.Text))
            {
                LblIconoVista.Text = iconoLabel.Text;
            }

            var textoLabel = labels.LastOrDefault();
            if (textoLabel is not null && !string.IsNullOrWhiteSpace(textoLabel.Text))
            {
                titulo = textoLabel.Text.Trim();
            }
        }

        await DisplayAlertAsync("En desarrollo", $"La vista '{titulo}' aún está pendiente de implementar.", "Entendido");
    }

    private Border? _itemActivo;

    private void ResaltarBoton(Border itemActivo)
    {
        if (_itemActivo is not null && !ReferenceEquals(_itemActivo, itemActivo))
        {
            AplicarEstadoVisualItem(_itemActivo, seleccionado: false);
        }

        AplicarEstadoVisualItem(itemActivo, seleccionado: true);
        _itemActivo = itemActivo;
        _ = PulsarItemMenuAsync(itemActivo);
    }

    private static async Task PulsarItemMenuAsync(Border item)
    {
        try
        {
            await item.ScaleToAsync(0.97, 45, Easing.CubicOut);
            await item.ScaleToAsync(1.0, 45, Easing.CubicIn);
        }
        catch
        {
            item.Scale = 1.0;
        }
    }

    private void AplicarEstadoVisualItem(Border item, bool seleccionado)
    {
        item.BackgroundColor = seleccionado
            ? Color.FromArgb("#2563EB")
            : Colors.Transparent;

        if (item.Content is not HorizontalStackLayout stack)
            return;

        Color colorTexto = seleccionado ? Colors.White : Color.FromArgb("#E0E7FF");
        foreach (var lbl in stack.Children.OfType<Label>())
        {
            lbl.TextColor = colorTexto;
        }

        if (seleccionado)
        {
            var iconoLabel = stack.Children
                .OfType<Label>()
                .FirstOrDefault(l => l.FontFamily == "MaterialIcons");

            if (iconoLabel is not null && !string.IsNullOrWhiteSpace(iconoLabel.Text))
            {
                LblIconoVista.Text = iconoLabel.Text;
            }
        }
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        AplicarMaximizadoActual();
        LimpiarFocoModoOscuro();
    }

    private void LimpiarFocoModoOscuro()
    {
        Dispatcher.Dispatch(() =>
        {
    #if WINDOWS
            if (PanelMenuLateral.Handler?.PlatformView is Microsoft.UI.Xaml.Controls.Panel nativePanel)
            {
                nativePanel.IsTabStop = true;
                nativePanel.UseSystemFocusVisuals = false;
                nativePanel.Focus(Microsoft.UI.Xaml.FocusState.Programmatic);
            }
    #endif
        });
    }

    private record VistaMenuConfig(string Clave, Border Item, Action Abrir);

    private List<VistaMenuConfig> _vistasMenu = [];

    private void ConfigurarVistasMenu()
    {
        _vistasMenu =
        [
            new("CAJA", ItemNavCaja, AbrirControlDeCaja),
            new("VENTAS", ItemNavVentas, AbrirPuntoDeVenta),
            new("LIBRO_VENTAS", ItemNavLibroVentas, AbrirLibroVentas),
            new("LIBRO_COMPRAS", ItemNavLibroCompras, AbrirLibroCompras),
            new("FOLIOS", ItemNavFolios, AbrirControlFolios),
            new("COMPRAS", ItemNavCompras, AbrirRecepcionCompras),
            new("CLIENTES", ItemNavClientes, AbrirClientes),
            new("COBRAR", ItemNavCobrar, AbrirCuentasPorCobrar),
            new("PEDIDOS", ItemNavPedidos, AbrirPedidos),
            new("PRODUCTOS", ItemNavProductos, AbrirProductos),
            new("USUARIOS", ItemNavUsuarios, () => OnNavegarUsuariosClicked(ItemNavUsuarios, EventArgs.Empty)),
            new("REPORTES", ItemNavReportes, AbrirReportes),
            new("CONFIGURACION", ItemNavConfiguracion, AbrirConfiguracion)
        ];

        foreach (var vista in _vistasMenu)
            AgregarHoverMenu(vista.Item);

        AgregarHoverMenu(ItemNavCerrarSesion);
        AgregarHoverMenu(ItemNavSalir);
    }

    private void AgregarHoverMenu(Border item)
    {
        var pointer = new PointerGestureRecognizer();
        pointer.PointerEntered += (_, _) =>
        {
            if (!ReferenceEquals(item, _itemActivo))
                item.BackgroundColor = Color.FromArgb("#24FFFFFF");
        };
        pointer.PointerExited += (_, _) =>
        {
            if (!ReferenceEquals(item, _itemActivo))
                item.BackgroundColor = Colors.Transparent;
        };
        item.GestureRecognizers.Add(pointer);
    }

    private void AbrirPrimeraVistaPermitida()
    {
        var vistasPermitidas = SistemaPOS.Core.Services.UsuarioService.ObtenerVistasPermitidas(_usuarioActual);

        var primeraVista = _vistasMenu.FirstOrDefault(v =>
            v.Item.IsVisible && vistasPermitidas.Contains(v.Clave));

        if (primeraVista is not null)
        {
            primeraVista.Abrir();
            return;
        }

        LblTituloVista.Text = "POS SYSTEM";
    }

    private void AplicarMaximizadoActual()
    {
        var window = this.Window ?? Application.Current?.Windows.FirstOrDefault();
        App.AplicarMaximizadoSiCorresponde(window);
    }

    private async void OnCerrarSesionClicked(object? sender, EventArgs e)
    {
        bool confirmar = await DisplayAlertAsync("Cerrar Sesión", "¿Deseas volver a la pantalla de inicio de sesión?", "Sí", "No");
        if (!confirmar)
        {
            return;
        }

        var login = new LoginPage();
        NavigationPage.SetHasNavigationBar(login, false);

        if (Application.Current?.Windows.FirstOrDefault() is Window win)
        {
            win.Page = new NavigationPage(login);
        }
    }

    private void OnSalirClicked(object? sender, EventArgs e)
    {
        Application.Current?.Quit();
    }
}