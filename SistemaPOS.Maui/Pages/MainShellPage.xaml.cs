using SistemaPOS.Core.Models;
using SistemaPOS.Maui.Modals;
using Microsoft.Maui.Storage;

namespace SistemaPOS.Maui.Pages;

public partial class MainShellPage : ContentPage
{
    private readonly Usuario? _usuarioActual;
    private Button? _botonActivo;
    private bool _menuColapsado;

    public MainShellPage(Usuario? usuario = null)
    {
        _usuarioActual = usuario;
        InitializeComponent();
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

        LblSesionActiva.Text = $"👤 Sesión Activa: {nombre} ({rol})";
    }

    private void AplicarPermisosPorRol()
    {
        var vistas = SistemaPOS.Core.Services.UsuarioService.ObtenerVistasPermitidas(_usuarioActual);

        BtnNavCaja.IsVisible = vistas.Contains("CAJA");
        BtnNavVentas.IsVisible = vistas.Contains("VENTAS");
        BtnNavLibroVentas.IsVisible = vistas.Contains("LIBRO_VENTAS");
        BtnNavLibroCompras.IsVisible = vistas.Contains("LIBRO_COMPRAS");
        BtnNavFolios.IsVisible = vistas.Contains("FOLIOS");
        BtnNavCompras.IsVisible = vistas.Contains("COMPRAS");
        BtnNavClientes.IsVisible = vistas.Contains("CLIENTES");
        BtnNavCobrar.IsVisible = vistas.Contains("COBRAR");
        BtnNavPedidos.IsVisible = vistas.Contains("PEDIDOS");
        BtnNavProductos.IsVisible = vistas.Contains("PRODUCTOS");
        BtnNavUsuarios.IsVisible = vistas.Contains("USUARIOS");
        BtnNavReportes.IsVisible = vistas.Contains("REPORTES");
        BtnNavConfiguracion.IsVisible = vistas.Contains("CONFIGURACION");
    }

    private void OnNavegarUsuariosClicked(object? sender, EventArgs e)
    {
        ResaltarBoton(BtnNavUsuarios);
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
        ResaltarBoton(BtnNavCaja);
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
        ResaltarBoton(BtnNavVentas);
        LblTituloVista.Text = "Punto de Venta DTE";

        var ventaPage = new VentaPage(_usuarioActual);
        ContentArea.Content = ventaPage.Content;
    }

    private async void OnNavegarSeccionClicked(object? sender, EventArgs e)
    {
        if (sender is not Button btn)
        {
            return;
        }

        string titulo = (btn.Text ?? "Sección").Trim();
        await DisplayAlertAsync("En desarrollo", $"La vista '{titulo}' aún está pendiente de implementar.", "Entendido");
    }

    private void ResaltarBoton(Button boton)
    {
        if (Resources.TryGetValue("NavItemStyle", out var itemStyleObj) && itemStyleObj is Style itemStyle)
        {
            foreach (var child in MenuStack.Children)
            {
                if (child is Button b)
                {
                    b.Style = itemStyle;
                }
            }
        }

        if (Resources.TryGetValue("NavActiveStyle", out var activeStyleObj) && activeStyleObj is Style activeStyle)
        {
            boton.Style = activeStyle;
        }

        _botonActivo = boton;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        AplicarMaximizadoActual();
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