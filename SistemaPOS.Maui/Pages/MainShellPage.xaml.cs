using SistemaPOS.Core.Models;
using SistemaPOS.Maui.Modals;
using Microsoft.Maui.Storage;

namespace SistemaPOS.Maui.Pages;

public partial class MainShellPage : ContentPage
{
    private readonly Usuario? _usuarioActual;
    private bool _menuColapsado;

    public MainShellPage(Usuario? usuario = null)
    {
        _usuarioActual = usuario;
        InitializeComponent();
        _itemActivo = ItemNavCaja;
        AplicarEstadoMenuLateral();
        CargarPreferenciaTema();

        ConfigurarCabeceraUsuario();
        AplicarPermisosPorRol();
        AbrirControlDeCaja();
    }

    private void CargarPreferenciaTema()
    {
        // Recuperar preferencia guardada (por defecto falso = claro)
        bool esModoOscuro = Preferences.Default.Get("Preferencias_ModoOscuro", false);
        
        // Evitar disparar el evento Toggled innecesariamente al cargar
        SwModoOscuro.Toggled -= OnModoOscuroToggled;
        SwModoOscuro.IsToggled = esModoOscuro;
        SwModoOscuro.Toggled += OnModoOscuroToggled;

        AplicarTema(esModoOscuro);
    }

    private void OnModoOscuroToggled(object? sender, ToggledEventArgs e)
    {
        bool esModoOscuro = e.Value;
        Preferences.Default.Set("Preferencias_ModoOscuro", esModoOscuro);
        AplicarTema(esModoOscuro);
    }

    private void AplicarTema(bool esModoOscuro)
    {
        // Cambiar el tema global de MAUI
        Application.Current!.UserAppTheme = esModoOscuro ? AppTheme.Dark : AppTheme.Light;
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

    private void OnNavegarUsuariosClicked(object? sender, EventArgs e)
    {
        ResaltarBoton(ItemNavUsuarios);
        LblTituloVista.Text = "Gestión de Usuarios y Permisos";

        var usuariosPage = new UsuariosPage(_usuarioActual);
        ContentArea.Content = usuariosPage.Content;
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
                : Color.FromArgb("#1E3A8A");
        }
    }

    private async void AbrirControlDeCaja()
    {
        _itemActivo = ItemNavCaja;
        ResaltarBoton(ItemNavCaja);
        LblTituloVista.Text = "Apertura y Cierre de Caja";

        var cajaPage = new CajaPage(_usuarioActual);
        cajaPage.AbrirCajaSolicitada += AbrirModalDeCajaAsync;
        cajaPage.ExtenderTurnoSolicitada += AbrirModalExtensionTurnoAsync;
        cajaPage.CerrarCajaSolicitada += AbrirModalCerrarCajaAsync;

        ContentArea.Content = cajaPage.Content;
        await cajaPage.CargarEstadoCajaDesdeDbAsync();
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
        var modal = new Modals.AbrirCajaModal(_usuarioActual);
        var nav = Navigation?.ModalStack is not null
            ? Navigation
            : Application.Current?.Windows.FirstOrDefault()?.Page?.Navigation;

        if (nav is null)
        {
            await DisplayAlertAsync("Navegación", "No hay pila de navegación disponible.", "Aceptar");
            return null;
        }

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

    private void AbrirPuntoDeVenta()
    {
        ResaltarBoton(ItemNavVentas);
        LblTituloVista.Text = "Punto de Venta DTE";

        var ventaPage = new VentaPage(_usuarioActual);
        ContentArea.Content = ventaPage.Content;
    }

    private async void OnNavegarSeccionClicked(object? sender, EventArgs e)
    {
        string titulo = "Sección";
        if (sender is Border border && border.Content is HorizontalStackLayout stack)
        {
            var labels = stack.Children.OfType<Label>().ToList();
            var iconoLabel = labels.FirstOrDefault(l => l.FontFamily == "Segoe Fluent Icons");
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
        var itemStyle = Resources.TryGetValue("NavItemBorderStyle", out var itemObj) ? itemObj as Style : null;
        var activeStyle = Resources.TryGetValue("NavActiveBorderStyle", out var activeObj) ? activeObj as Style : null;

        foreach (var child in MenuStack.Children)
        {
            if (child is not Border b)
                continue;

            bool esSeleccionado = ReferenceEquals(b, itemActivo);

            if (esSeleccionado && activeStyle is not null)
                b.Style = activeStyle;
            else if (itemStyle is not null)
                b.Style = itemStyle;

            b.BackgroundColor = esSeleccionado
                ? Color.FromArgb("#2563EB")
                : Colors.Transparent;

            if (b.Content is HorizontalStackLayout stack)
            {
                foreach (var lbl in stack.Children.OfType<Label>())
                {
                    lbl.TextColor = esSeleccionado
                        ? Colors.White
                        : Color.FromArgb("#E0E7FF");
                }

                if (esSeleccionado)
                {
                    var iconoLabel = stack.Children
                        .OfType<Label>()
                        .FirstOrDefault(l => l.FontFamily == "Segoe Fluent Icons");

                    if (iconoLabel is not null && !string.IsNullOrWhiteSpace(iconoLabel.Text))
                    {
                        LblIconoVista.Text = iconoLabel.Text;
                    }
                }
            }
        }

        _itemActivo = itemActivo;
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
            if (SwModoOscuro.Handler?.PlatformView is Microsoft.UI.Xaml.Controls.ToggleSwitch nativeSwitch)
            {
                nativeSwitch.IsTabStop = false;
            }

            if (BtnToggleMenu.Handler?.PlatformView is Microsoft.UI.Xaml.Controls.Button nativeToggleBtn)
            {
                nativeToggleBtn.IsTabStop = false;
            }

            if (ContentArea.Handler?.PlatformView is Microsoft.UI.Xaml.FrameworkElement contentElement)
            {
                contentElement.Focus(Microsoft.UI.Xaml.FocusState.Programmatic);
            }
    #endif
        });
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