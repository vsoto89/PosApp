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

        ConfigurarCabeceraUsuario();
        AplicarPermisosPorRol();
        AbrirControlDeCaja();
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
        string rol = _usuarioActual?.Rol ?? "Administrador";

        if (rol.Equals("Vendedor", StringComparison.OrdinalIgnoreCase))
        {
            BtnNavCaja.IsVisible = false;
            BtnNavVentas.IsVisible = true;
            BtnNavLibroVentas.IsVisible = false;
            BtnNavLibroCompras.IsVisible = false;
            BtnNavFolios.IsVisible = false;
            BtnNavCompras.IsVisible = false;
            BtnNavClientes.IsVisible = false;
            BtnNavCobrar.IsVisible = false;
            BtnNavPedidos.IsVisible = true;
            BtnNavProductos.IsVisible = false;
            BtnNavUsuarios.IsVisible = false;
            BtnNavReportes.IsVisible = false;
            BtnNavConfiguracion.IsVisible = false;
            return;
        }

        if (rol.Equals("Bodeguero", StringComparison.OrdinalIgnoreCase))
        {
            BtnNavCaja.IsVisible = false;
            BtnNavVentas.IsVisible = false;
            BtnNavLibroVentas.IsVisible = false;
            BtnNavLibroCompras.IsVisible = false;
            BtnNavFolios.IsVisible = false;
            BtnNavCompras.IsVisible = true;
            BtnNavClientes.IsVisible = false;
            BtnNavCobrar.IsVisible = false;
            BtnNavPedidos.IsVisible = false;
            BtnNavProductos.IsVisible = false;
            BtnNavUsuarios.IsVisible = false;
            BtnNavReportes.IsVisible = false;
            BtnNavConfiguracion.IsVisible = false;
            return;
        }

        if (rol.Equals("Cajero", StringComparison.OrdinalIgnoreCase))
        {
            BtnNavCaja.IsVisible = true;
            BtnNavVentas.IsVisible = true;
            BtnNavLibroVentas.IsVisible = false;
            BtnNavLibroCompras.IsVisible = false;
            BtnNavFolios.IsVisible = false;
            BtnNavCompras.IsVisible = false;
            BtnNavClientes.IsVisible = false;
            BtnNavCobrar.IsVisible = false;
            BtnNavPedidos.IsVisible = true;
            BtnNavProductos.IsVisible = false;
            BtnNavUsuarios.IsVisible = false;
            BtnNavReportes.IsVisible = false;
            BtnNavConfiguracion.IsVisible = false;
            return;
        }

        BtnNavCaja.IsVisible = true;
        BtnNavVentas.IsVisible = true;
        BtnNavLibroVentas.IsVisible = true;
        BtnNavLibroCompras.IsVisible = true;
        BtnNavFolios.IsVisible = true;
        BtnNavCompras.IsVisible = true;
        BtnNavClientes.IsVisible = true;
        BtnNavCobrar.IsVisible = true;
        BtnNavPedidos.IsVisible = true;
        BtnNavProductos.IsVisible = true;
        BtnNavUsuarios.IsVisible = true;
        BtnNavReportes.IsVisible = true;
        BtnNavConfiguracion.IsVisible = true;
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

    private void AbrirControlDeCaja()
    {
        ResaltarBoton(BtnNavCaja);
        LblTituloVista.Text = "Apertura y Cierre de Caja";

        var cajaPage = new CajaPage(_usuarioActual);
        cajaPage.AbrirCajaSolicitada += AbrirModalDeCajaAsync;

        ContentArea.Content = cajaPage.Content;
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