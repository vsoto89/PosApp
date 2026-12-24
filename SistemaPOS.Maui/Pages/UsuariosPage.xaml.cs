using Microsoft.Extensions.DependencyInjection;
using SistemaPOS.Core.Models;
using SistemaPOS.Core.Services;
using SistemaPOS.Maui.Helpers;

namespace SistemaPOS.Maui.Pages;

public sealed class UsuarioFilaVm
{
    public int UsuarioID { get; init; }
    public string NombreUsuario { get; init; } = string.Empty;
    public string NombreCompleto { get; init; } = string.Empty;
    public string Rol { get; init; } = string.Empty;
    public string? PermisosVistas { get; init; }
    public int HorasTurno { get; init; }
    public bool Estado { get; init; }

    public string EstadoTexto => Estado ? "Activo" : "Inactivo";
    public Color EstadoColor => Estado ? Color.FromArgb("#10B981") : Color.FromArgb("#94A3B8");
}

public partial class UsuariosPage : ContentPage
{
    private readonly Usuario? _usuarioActual;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly Dictionary<string, CheckBox> _checksVistas = new(StringComparer.OrdinalIgnoreCase);

    private UsuarioFilaVm? _seleccionado;
    private bool _modoEdicion;
    private bool _modoCreacion;
    private bool _enModoFormulario => _modoEdicion || _modoCreacion;
    private int _adminsActivosCount;

    public UsuariosPage(Usuario? usuarioActual = null)
    {
        _usuarioActual = usuarioActual;
        _scopeFactory = Application.Current?.Handler?.MauiContext?.Services.GetRequiredService<IServiceScopeFactory>()
            ?? throw new InvalidOperationException("No se pudo obtener IServiceScopeFactory desde el contenedor de servicios.");

        InitializeComponent();

        ConstruirCheckboxesVistas();
        InicializarFiltros();
        CargarDatos();
    }

    private void ConstruirCheckboxesVistas()
    {
        StackPermisosVistas.Children.Clear();
        _checksVistas.Clear();

        foreach (var vista in VistasSistema.Todas)
        {
            var chk = new CheckBox
            {
                IsEnabled = false,
                Color = Color.FromArgb("#2563EB"),
                VerticalOptions = LayoutOptions.Center
            };

            var lblGlifo = new Label
            {
                Text = ObtenerGlifoVista(vista.Clave),
                FontFamily = "MaterialIcons",
                FontSize = 13,
                VerticalOptions = LayoutOptions.Center
            };
            lblGlifo.SetAppThemeColor(Label.TextColorProperty, Color.FromArgb("#2563EB"), Color.FromArgb("#60A5FA"));

            var lbl = new Label
            {
                Text = vista.Etiqueta,
                FontSize = 12,
                VerticalOptions = LayoutOptions.Center
            };
            lbl.SetAppThemeColor(Label.TextColorProperty, Color.FromArgb("#0F172A"), Color.FromArgb("#F1F5F9"));

            var fila = new HorizontalStackLayout
            {
                Spacing = 6,
                Children = { chk, lblGlifo, lbl }
            };

            _checksVistas[vista.Clave] = chk;
            StackPermisosVistas.Children.Add(fila);
        }
    }

    private static string ObtenerGlifoVista(string clave) => clave.Trim().ToUpperInvariant() switch
    {
        "CAJA" => IconosPos.Dinero,
        "VENTAS" => IconosPos.Carrito,
        "LIBRO_VENTAS" => IconosPos.Boleta,
        "LIBRO_COMPRAS" => IconosPos.Factura,
        "FOLIOS" => IconosPos.Folios,
        "COMPRAS" => IconosPos.Paquete,
        "CLIENTES" => IconosPos.GrupoUsuarios,
        "COBRAR" => IconosPos.Ticket,
        "PEDIDOS" => IconosPos.APlazo,
        "PRODUCTOS" => IconosPos.PagoMultiple,
        "USUARIOS" => IconosPos.Usuario,
        "REPORTES" => IconosPos.GraficoBarras,
        "CONFIGURACION" => IconosPos.Configuracion,
        _ => IconosPos.VistaPrevia
    };

    private void InicializarFiltros()
    {
        PkrFiltroEstado.ItemsSource = new List<string> { "Todos", "Activos", "Inactivos" };
        PkrFiltroEstado.SelectedIndex = 0;

        RefrescarRolesDisponibles(mantenerFiltro: "Todos");
    }

    private void RefrescarRolesDisponibles(string mantenerFiltro)
    {
        using var scope = _scopeFactory.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<UsuarioService>();

        var rolesExistentes = service.ObtenerRolesDisponibles();

        var rolesFiltro = new List<string> { "Todos" };
        rolesFiltro.AddRange(rolesExistentes);

        PkrFiltroRol.ItemsSource = rolesFiltro;
        int idx = rolesFiltro.FindIndex(r => r.Equals(mantenerFiltro, StringComparison.OrdinalIgnoreCase));
        PkrFiltroRol.SelectedIndex = idx >= 0 ? idx : 0;

    }

    private void CargarDatos()
    {
        string filtro = (TxtBuscarUsuario.Text ?? string.Empty).Trim();
        string rol = PkrFiltroRol.SelectedItem?.ToString() ?? "Todos";
        string estado = PkrFiltroEstado.SelectedItem?.ToString() ?? "Todos";

        using var scope = _scopeFactory.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<UsuarioService>();

        var todos = service.ObtenerUsuarios();
        _adminsActivosCount = todos.Count(u =>
            u.Estado && u.Rol.Equals("Administrador", StringComparison.OrdinalIgnoreCase));

        LblTotalUsuarios.Text = todos.Count.ToString();
        LblUsuariosActivos.Text = todos.Count(u => u.Estado).ToString();
        LblUsuariosInactivos.Text = todos.Count(u => !u.Estado).ToString();

        var filtrados = service.ObtenerUsuarios(filtro, rol, estado)
            .Select(u => new UsuarioFilaVm
            {
                UsuarioID = u.UsuarioID,
                NombreUsuario = u.NombreUsuario,
                NombreCompleto = u.NombreCompleto,
                Rol = u.Rol,
                PermisosVistas = u.PermisosVistas,
                HorasTurno = u.HorasTurno,
                Estado = u.Estado
            })
            .ToList();

        CvUsuarios.ItemsSource = filtrados;
        LblContadorUsuarios.Text = $"Mostrando {filtrados.Count} usuario(s)";

        if (_seleccionado is not null)
        {
            var actualizado = filtrados.FirstOrDefault(x => x.UsuarioID == _seleccionado.UsuarioID);
            _seleccionado = actualizado;
            CvUsuarios.SelectedItem = actualizado;
            MostrarDetalle(actualizado);
        }
        else
        {
            MostrarDetalle(null);
        }
    }

    private bool EsUltimoAdminActivo(UsuarioFilaVm u)
    {
        return u.Estado &&
               u.Rol.Equals("Administrador", StringComparison.OrdinalIgnoreCase) &&
               _adminsActivosCount <= 1;
    }
    private bool EsSesionActual(UsuarioFilaVm u)
    {
        return _usuarioActual is not null && _usuarioActual.UsuarioID == u.UsuarioID;
    }

    private void AplicarBadgeEstado(UsuarioFilaVm? u)
    {
        if (u is null)
        {
            BadgeEstadoLectura.SetAppThemeColor(Border.BackgroundColorProperty, Color.FromArgb("#F1F5F9"), Color.FromArgb("#273549"));
            LblEstadoBadge.Text = "Sin selección";
            LblEstadoBadge.SetAppThemeColor(Label.TextColorProperty, Color.FromArgb("#64748B"), Color.FromArgb("#94A3B8"));
            return;
        }

        if (u.Estado)
        {
            BadgeEstadoLectura.SetAppThemeColor(Border.BackgroundColorProperty, Color.FromArgb("#DCFCE7"), Color.FromArgb("#052E16"));
            LblEstadoBadge.Text = "● Cuenta activa";
            LblEstadoBadge.SetAppThemeColor(Label.TextColorProperty, Color.FromArgb("#15803D"), Color.FromArgb("#6EE7B7"));
        }
        else
        {
            BadgeEstadoLectura.SetAppThemeColor(Border.BackgroundColorProperty, Color.FromArgb("#F1F5F9"), Color.FromArgb("#273549"));
            LblEstadoBadge.Text = "○ Cuenta inactiva";
            LblEstadoBadge.SetAppThemeColor(Label.TextColorProperty, Color.FromArgb("#64748B"), Color.FromArgb("#94A3B8"));
        }
    }
    


    private void MostrarDetalle(UsuarioFilaVm? u)
    {
        if (u is null)
        {
            LblSubtituloDetalle.Text = "Selecciona un usuario para ver o editar";
            TxtDetalleUsuario.Text = string.Empty;
            TxtDetalleNombre.Text = string.Empty;
            TxtDetalleRol.Text = string.Empty;
            TxtDetalleHoras.Text = string.Empty;
            TxtDetalleClave.Text = string.Empty;
            SwtDetalleEstado.IsToggled = false;
            AplicarBadgeEstado(null);

            BtnEditarGuardar.IsEnabled = false;
            BtnEditarGuardar.Opacity = 0.45;
            BtnCancelarEliminar.IsEnabled = false;
            BtnCancelarEliminar.Opacity = 0.45;
            EstablecerPermisosEnUI(new HashSet<string>(), esAdmin: false);
            return;
        }

        LblSubtituloDetalle.Text = $"ID #{u.UsuarioID} — @{u.NombreUsuario}";
        TxtDetalleUsuario.Text = u.NombreUsuario;
        TxtDetalleNombre.Text = u.NombreCompleto;
        TxtDetalleRol.Text = u.Rol;
        TxtDetalleHoras.Text = u.HorasTurno.ToString();
        TxtDetalleClave.Text = string.Empty;
        SwtDetalleEstado.IsToggled = u.Estado;
        AplicarBadgeEstado(u);

        BtnEditarGuardar.IsEnabled = true;
        BtnEditarGuardar.Opacity = 1;

        bool protegerAdmin = EsUltimoAdminActivo(u) || EsSesionActual(u);
        bool puedeCancelarEliminar = _modoEdicion || !protegerAdmin;
        BtnCancelarEliminar.IsEnabled = puedeCancelarEliminar;
        BtnCancelarEliminar.Opacity = puedeCancelarEliminar ? 1 : 0.45;

        bool esAdmin = u.Rol.Equals("Administrador", StringComparison.OrdinalIgnoreCase);
        var vistas = UsuarioService.ObtenerVistasPermitidas(new Usuario
        {
            Rol = u.Rol,
            PermisosVistas = u.PermisosVistas
        });

        EstablecerPermisosEnUI(vistas, esAdmin);
    }


    private void ConfigurarModoFormulario(bool activar, bool esCreacion)
    {
        _modoEdicion = activar && !esCreacion;
        _modoCreacion = activar && esCreacion;

        OverlayGrillaBloqueada.IsVisible = activar;
        BtnNuevoUsuario.IsEnabled = !activar;

        LblTituloDetalle.Text = _modoCreacion ? "Registrar usuario" : "Detalles del usuario";
        if (_modoCreacion)
        {
            LblSubtituloDetalle.Text = "Completa los datos y permisos del nuevo usuario";
            LblEtiquetaClave.Text = "Contraseña inicial *";
            TxtDetalleClave.Placeholder = "Ingresa contraseña inicial";
        }
        else
        {
            LblEtiquetaClave.Text = "Nueva contraseña (vacío = mantener actual)";
            TxtDetalleClave.Placeholder = "••••••••";
        }

        bool protegerAdmin = !_modoCreacion &&
                             _seleccionado is not null &&
                             (EsUltimoAdminActivo(_seleccionado) || EsSesionActual(_seleccionado));

        TxtDetalleUsuario.IsReadOnly = !activar;
        TxtDetalleNombre.IsReadOnly = !activar;
        TxtDetalleRol.IsReadOnly = !activar || protegerAdmin;
        BtnElegirRolExistente.IsVisible = activar && !protegerAdmin;
        TxtDetalleHoras.IsReadOnly = !activar;
        TxtDetalleClave.IsReadOnly = !activar;

        BadgeEstadoLectura.IsVisible = !activar;
        PanelSwitchEstadoEdicion.IsVisible = activar;
        SwtDetalleEstado.IsEnabled = activar && !protegerAdmin;

        if (activar)
        {
            BtnEditarGuardar.Text = "Guardar";
            BtnEditarGuardar.ImageSource = CrearIconoBoton(IconosPos.Guardar, Colors.White, Colors.White);
            BtnEditarGuardar.TextColor = Colors.White;
            BtnEditarGuardar.BackgroundColor = Color.FromArgb("#10B981");
            BtnEditarGuardar.IsEnabled = true;
            BtnEditarGuardar.Opacity = 1;

            BtnCancelarEliminar.Text = "Cancelar";
            BtnCancelarEliminar.ImageSource = CrearIconoBoton(IconosPos.Cancelar, Color.FromArgb("#0F172A"), Color.FromArgb("#F1F5F9"));
            BtnCancelarEliminar.SetAppThemeColor(Button.TextColorProperty, Color.FromArgb("#0F172A"), Color.FromArgb("#F1F5F9"));
            BtnCancelarEliminar.SetAppThemeColor(Button.BackgroundColorProperty, Color.FromArgb("#E2E8F0"), Color.FromArgb("#334155"));
            BtnCancelarEliminar.IsEnabled = true;
            BtnCancelarEliminar.Opacity = 1;
        }
        else
        {
            bool tieneSeleccion = _seleccionado is not null;
            bool puedeEliminar = tieneSeleccion && !protegerAdmin;

            BtnEditarGuardar.Text = "Editar";
            BtnEditarGuardar.ImageSource = CrearIconoBoton(IconosPos.Editar, Color.FromArgb("#1D4ED8"), Color.FromArgb("#60A5FA"));
            BtnEditarGuardar.SetAppThemeColor(Button.TextColorProperty, Color.FromArgb("#1D4ED8"), Color.FromArgb("#60A5FA"));
            BtnEditarGuardar.SetAppThemeColor(Button.BackgroundColorProperty, Color.FromArgb("#EFF6FF"), Color.FromArgb("#172554"));
            BtnEditarGuardar.IsEnabled = tieneSeleccion;
            BtnEditarGuardar.Opacity = tieneSeleccion ? 1 : 0.45;

            BtnCancelarEliminar.Text = "Eliminar";
            BtnCancelarEliminar.ImageSource = CrearIconoBoton(IconosPos.Eliminar, Color.FromArgb("#DC2626"), Color.FromArgb("#FCA5A5"));
            BtnCancelarEliminar.SetAppThemeColor(Button.TextColorProperty, Color.FromArgb("#DC2626"), Color.FromArgb("#FCA5A5"));
            BtnCancelarEliminar.SetAppThemeColor(Button.BackgroundColorProperty, Color.FromArgb("#FEF2F2"), Color.FromArgb("#450A0A"));
            BtnCancelarEliminar.IsEnabled = puedeEliminar;
            BtnCancelarEliminar.Opacity = puedeEliminar ? 1 : 0.45;
        }

        bool esAdmin = (TxtDetalleRol.Text ?? string.Empty).Trim().Equals("Administrador", StringComparison.OrdinalIgnoreCase);
        var marcadas = _checksVistas.Where(x => x.Value.IsChecked).Select(x => x.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        EstablecerPermisosEnUI(marcadas, esAdmin);
    }

    private async void OnElegirRolExistenteClicked(object? sender, EventArgs e)
    {
        if (!_enModoFormulario)
        {
            return;
        }

        List<string> roles;
        using (var scope = _scopeFactory.CreateScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<UsuarioService>();
            roles = service.ObtenerRolesDisponibles();
        }

        if (roles.Count == 0)
        {
            return;
        }

#if WINDOWS
        if (BtnElegirRolExistente.Handler?.PlatformView is Microsoft.UI.Xaml.FrameworkElement anchor)
        {
            var flyout = new Microsoft.UI.Xaml.Controls.MenuFlyout();

            foreach (var rol in roles)
            {
                var item = new Microsoft.UI.Xaml.Controls.MenuFlyoutItem
                {
                    Text = rol
                };

                item.Click += (_, _) =>
                {
                    TxtDetalleRol.Text = rol;
                    ActualizarPermisosPorCambioDeRol(rol);
                };

                flyout.Items.Add(item);
            }

            flyout.ShowAt(anchor);
            return;
        }
#endif

        var hostPage = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
        string? elegido = await hostPage.DisplayActionSheetAsync(
            "Seleccionar rol existente",
            "Cancelar",
            null,
            roles.ToArray());

        if (!string.IsNullOrWhiteSpace(elegido) && !elegido.Equals("Cancelar", StringComparison.OrdinalIgnoreCase))
        {
            TxtDetalleRol.Text = elegido;
            ActualizarPermisosPorCambioDeRol(elegido);
        }
    }

    private void OnDetalleRolTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (!_enModoFormulario)
        {
            return;
        }

        ActualizarPermisosPorCambioDeRol((e.NewTextValue ?? string.Empty).Trim());
    }

    private void EstablecerPermisosEnUI(HashSet<string> vistasHabilitadas, bool esAdmin)
    {
        LblAvisoPermisos.Text = esAdmin
            ? "El rol Administrador tiene acceso automático a todas las vistas."
            : "Marca las vistas a las que podrá acceder este usuario.";

        foreach (var par in _checksVistas)
        {
            par.Value.IsChecked = esAdmin || vistasHabilitadas.Contains(par.Key);
            par.Value.IsEnabled = _enModoFormulario && !esAdmin;
        }

        bool puedeEditarVistas = _enModoFormulario && !esAdmin;
        BtnMarcarTodas.IsEnabled = puedeEditarVistas;
        BtnLimpiarPermisos.IsEnabled = puedeEditarVistas;
        PanelAccionesRapidasPermisos.IsVisible = !esAdmin;
    }

    private void ActualizarPermisosPorCambioDeRol(string rolTexto)
    {
        bool esAdmin = rolTexto.Equals("Administrador", StringComparison.OrdinalIgnoreCase);
        var actuales = _checksVistas.Where(x => x.Value.IsChecked).Select(x => x.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        EstablecerPermisosEnUI(actuales, esAdmin);
    }

    private void OnUsuarioSeleccionadoChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_modoEdicion)
        {
            CvUsuarios.SelectedItem = _seleccionado;
            return;
        }

        _seleccionado = e.CurrentSelection.FirstOrDefault() as UsuarioFilaVm;
        MostrarDetalle(_seleccionado);
    }

    private static FontImageSource CrearIconoBoton(string glyph, Color lightColor, Color darkColor)
    {
        bool esOscuro = Application.Current?.RequestedTheme == AppTheme.Dark;
        return new FontImageSource
        {
            Glyph = glyph,
            FontFamily = "MaterialIcons",
            Size = 14,
            Color = esOscuro ? darkColor : lightColor
        };
    }

    private async void OnEditarGuardarClicked(object? sender, EventArgs e)
    {
        if (!_modoCreacion && (_seleccionado is null || !BtnEditarGuardar.IsEnabled))
        {
            return;
        }

        if (!_enModoFormulario)
        {
            ConfigurarModoFormulario(activar: true, esCreacion: false);
            return;
        }

        string usuarioLogin = (TxtDetalleUsuario.Text ?? string.Empty).Trim();
        string nombreCompleto = (TxtDetalleNombre.Text ?? string.Empty).Trim();
        string rol = (TxtDetalleRol.Text ?? string.Empty).Trim();
        string claveNueva = TxtDetalleClave.Text ?? string.Empty;

        if (string.IsNullOrWhiteSpace(usuarioLogin))
        {
            await DisplayAlertAsync("Validación", "El nombre de usuario es obligatorio.", "Aceptar");
            return;
        }

        if (_modoCreacion && string.IsNullOrWhiteSpace(claveNueva))
        {
            await DisplayAlertAsync("Validación", "La contraseña inicial es obligatoria para un nuevo usuario.", "Aceptar");
            return;
        }

        if (!int.TryParse((TxtDetalleHoras.Text ?? string.Empty).Trim(), out int horas) || horas < 1 || horas > 24)
        {
            await DisplayAlertAsync("Validación", "Las horas de turno deben estar entre 1 y 24.", "Aceptar");
            return;
        }

        try
        {
            bool esAdmin = rol.Equals("Administrador", StringComparison.OrdinalIgnoreCase);
            string? permisosJson = esAdmin
                ? null
                : UsuarioService.SerializarVistas(_checksVistas.Where(k => k.Value.IsChecked).Select(k => k.Key));

            var entidad = new Usuario
            {
                UsuarioID = _modoCreacion ? 0 : _seleccionado!.UsuarioID,
                NombreUsuario = usuarioLogin,
                NombreCompleto = nombreCompleto,
                Rol = string.IsNullOrWhiteSpace(rol) ? "Vendedor" : rol,
                PermisosVistas = permisosJson,
                HorasTurno = horas,
                Clave = _modoCreacion ? claveNueva : (string.IsNullOrWhiteSpace(claveNueva) ? string.Empty : claveNueva),
                Estado = _modoCreacion ? true : SwtDetalleEstado.IsToggled
            };

            using var scope = _scopeFactory.CreateScope();
            var service = scope.ServiceProvider.GetRequiredService<UsuarioService>();
            service.GuardarUsuario(entidad, esNuevo: _modoCreacion, usuarioActualId: _usuarioActual?.UsuarioID);

            bool eraCreacion = _modoCreacion;
            ConfigurarModoFormulario(activar: false, esCreacion: false);
            RefrescarRolesDisponibles(PkrFiltroRol.SelectedItem?.ToString() ?? "Todos");
            CargarDatos();

            await DisplayAlertAsync(
                eraCreacion ? "Usuario creado" : "Guardado",
                eraCreacion
                    ? $"Se registró el usuario '@{usuarioLogin}' correctamente."
                    : "Datos y permisos actualizados correctamente.",
                "Aceptar");
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Error", ex.Message, "Aceptar");
        }
    }

    private async void OnCancelarEliminarClicked(object? sender, EventArgs e)
    {
        if (!_enModoFormulario && (_seleccionado is null || !BtnCancelarEliminar.IsEnabled))
        {
            return;
        }

        if (_modoCreacion)
        {
            ConfigurarModoFormulario(activar: false, esCreacion: false);
            MostrarDetalle(_seleccionado);
            return;
        }

        if (_seleccionado is null)
        {
            return;
        }

        if (_modoEdicion)
        {
            ConfigurarModoFormulario(activar: false, esCreacion: false);
            MostrarDetalle(_seleccionado);
            return;
        }

        var hostPage = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
        bool confirmar = await hostPage.DisplayAlertAsync(
            "Eliminar usuario",
            $"¿Deseas eliminar permanentemente a '{_seleccionado.NombreUsuario}'? Si tiene historial de caja, se te pedirá desactivarlo.",
            "Eliminar",
            "Cancelar");

        if (!confirmar)
        {
            return;
        }

        try
        {
            using var scope = _scopeFactory.CreateScope();
            var service = scope.ServiceProvider.GetRequiredService<UsuarioService>();
            service.EliminarUsuario(_seleccionado.UsuarioID, _usuarioActual?.UsuarioID);

            _seleccionado = null;
            RefrescarRolesDisponibles(PkrFiltroRol.SelectedItem?.ToString() ?? "Todos");
            CargarDatos();
            await hostPage.DisplayAlertAsync("Eliminado", "El usuario fue eliminado correctamente.", "Aceptar");
        }
        catch (Exception ex)
        {
            await hostPage.DisplayAlertAsync("No se pudo eliminar", ex.Message, "Aceptar");
        }
    }

    private async void OnMarcarTodasPermisosClicked(object? sender, EventArgs e)
    {
        foreach (var par in _checksVistas)
        {
            par.Value.IsChecked = true;
        }

        await BtnMarcarTodas.ScaleToAsync(0.95, 70);
        await BtnMarcarTodas.ScaleToAsync(1.0, 70);
    }

    private async void OnLimpiarPermisosClicked(object? sender, EventArgs e)
    {
        foreach (var par in _checksVistas)
        {
            par.Value.IsChecked = false;
        }

        await BtnLimpiarPermisos.ScaleToAsync(0.95, 70);
        await BtnLimpiarPermisos.ScaleToAsync(1.0, 70);
    }

    private void ActivarPestanaInformacion()
    {
        PanelTabInformacion.IsVisible = true;
        PanelTabPermisos.IsVisible = false;

        BtnTabInformacion.BackgroundColor = Color.FromArgb("#2563EB");
        LblIconoTabInformacion.TextColor = Colors.White;
        LblTextoTabInformacion.TextColor = Colors.White;

        BtnTabPermisos.SetAppThemeColor(Border.BackgroundColorProperty, Color.FromArgb("#F1F5F9"), Color.FromArgb("#273549"));
        LblIconoTabPermisos.SetAppThemeColor(Label.TextColorProperty, Color.FromArgb("#334155"), Color.FromArgb("#F1F5F9"));
        LblTextoTabPermisos.SetAppThemeColor(Label.TextColorProperty, Color.FromArgb("#334155"), Color.FromArgb("#F1F5F9"));
    }

    private void OnTabInformacionClicked(object? sender, TappedEventArgs e)
    {
        ActivarPestanaInformacion();
    }

    private void OnTabPermisosClicked(object? sender, TappedEventArgs e)
    {
        PanelTabInformacion.IsVisible = false;
        PanelTabPermisos.IsVisible = true;

        BtnTabPermisos.BackgroundColor = Color.FromArgb("#2563EB");
        LblIconoTabPermisos.TextColor = Colors.White;
        LblTextoTabPermisos.TextColor = Colors.White;

        BtnTabInformacion.SetAppThemeColor(Border.BackgroundColorProperty, Color.FromArgb("#F1F5F9"), Color.FromArgb("#273549"));
        LblIconoTabInformacion.SetAppThemeColor(Label.TextColorProperty, Color.FromArgb("#334155"), Color.FromArgb("#F1F5F9"));
        LblTextoTabInformacion.SetAppThemeColor(Label.TextColorProperty, Color.FromArgb("#334155"), Color.FromArgb("#F1F5F9"));
    }

    private void OnNuevoUsuarioClicked(object? sender, EventArgs e)
    {
        if (_enModoFormulario)
        {
            return;
        }

        CvUsuarios.SelectedItem = null;
        _seleccionado = null;

        TxtDetalleUsuario.Text = string.Empty;
        TxtDetalleNombre.Text = string.Empty;
        TxtDetalleRol.Text = string.Empty;
        TxtDetalleHoras.Text = "9";
        TxtDetalleClave.Text = string.Empty;
        SwtDetalleEstado.IsToggled = true;

        ActivarPestanaInformacion();
        ConfigurarModoFormulario(activar: true, esCreacion: true);
        EstablecerPermisosEnUI(VistasSistema.ClavesPorDefectoSegunRol(string.Empty), esAdmin: false);
    }

    private void OnFiltroChanged(object? sender, EventArgs e)
    {
        if (_modoEdicion)
        {
            return;
        }
        CargarDatos();
    }

    private void OnRecargarClicked(object? sender, EventArgs e)
    {
        if (_modoEdicion)
        {
            return;
        }
        TxtBuscarUsuario.Text = string.Empty;
        PkrFiltroRol.SelectedIndex = 0;
        PkrFiltroEstado.SelectedIndex = 0;
        CargarDatos();
    }
}