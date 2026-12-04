using Microsoft.Extensions.DependencyInjection;
using SistemaPOS.Core.Models;
using SistemaPOS.Core.Services;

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

            var lbl = new Label
            {
                Text = $"{vista.Icono} {vista.Etiqueta}",
                FontSize = 12,
                TextColor = Color.FromArgb("#0F172A"),
                VerticalOptions = LayoutOptions.Center
            };

            var fila = new HorizontalStackLayout
            {
                Spacing = 6,
                Children = { chk, lbl }
            };

            _checksVistas[vista.Clave] = chk;
            StackPermisosVistas.Children.Add(fila);
        }
    }

    private void InicializarFiltros()
    {
        PkrFiltroEstado.ItemsSource = new List<string> { "Todos", "Activos", "Inactivos" };
        PkrFiltroEstado.SelectedIndex = 0;

        RefrescarFiltroRoles(mantenerSeleccion: "Todos");
    }

    private void RefrescarFiltroRoles(string mantenerSeleccion)
    {
        using var scope = _scopeFactory.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<UsuarioService>();

        var roles = new List<string> { "Todos" };
        roles.AddRange(service.ObtenerRolesDisponibles());

        PkrFiltroRol.ItemsSource = roles;
        int idx = roles.FindIndex(r => r.Equals(mantenerSeleccion, StringComparison.OrdinalIgnoreCase));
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
            LblDetalleEstadoTexto.Text = "Sin selección";

            BtnEditarGuardar.IsEnabled = false;
            BtnCancelarEliminar.IsEnabled = false;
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
        LblDetalleEstadoTexto.Text = u.Estado ? "Cuenta activa" : "Cuenta inactiva";

        BtnEditarGuardar.IsEnabled = true;
        BtnCancelarEliminar.IsEnabled = true;

        bool esAdmin = u.Rol.Equals("Administrador", StringComparison.OrdinalIgnoreCase);
        var vistas = UsuarioService.ObtenerVistasPermitidas(new Usuario
        {
            Rol = u.Rol,
            PermisosVistas = u.PermisosVistas
        });

        EstablecerPermisosEnUI(vistas, esAdmin);
    }

    private void EstablecerPermisosEnUI(HashSet<string> vistasHabilitadas, bool esAdmin)
    {
        foreach (var par in _checksVistas)
        {
            par.Value.IsChecked = esAdmin || vistasHabilitadas.Contains(par.Key);
            par.Value.IsEnabled = _modoEdicion && !esAdmin;
        }

        BtnRestablecerRol.IsEnabled = _modoEdicion && !esAdmin;
    }

    private void ConfigurarModoEdicion(bool activar)
    {
        _modoEdicion = activar;
        OverlayGrillaBloqueada.IsVisible = activar;
        BtnNuevoUsuario.IsEnabled = !activar;

        TxtDetalleUsuario.IsReadOnly = !activar;
        TxtDetalleNombre.IsReadOnly = !activar;
        TxtDetalleRol.IsReadOnly = !activar;
        TxtDetalleHoras.IsReadOnly = !activar;
        TxtDetalleClave.IsReadOnly = !activar;
        SwtDetalleEstado.IsEnabled = activar;

        if (activar)
        {
            BtnEditarGuardar.Text = "💾 Guardar";
            BtnEditarGuardar.BackgroundColor = Color.FromArgb("#10B981");
            BtnEditarGuardar.TextColor = Colors.White;

            BtnCancelarEliminar.Text = "✖ Cancelar";
            BtnCancelarEliminar.BackgroundColor = Color.FromArgb("#E2E8F0");
            BtnCancelarEliminar.TextColor = Color.FromArgb("#0F172A");
        }
        else
        {
            BtnEditarGuardar.Text = "✏️ Editar";
            BtnEditarGuardar.BackgroundColor = Color.FromArgb("#EFF6FF");
            BtnEditarGuardar.TextColor = Color.FromArgb("#1D4ED8");

            BtnCancelarEliminar.Text = "🗑️ Eliminar";
            BtnCancelarEliminar.BackgroundColor = Color.FromArgb("#FEF2F2");
            BtnCancelarEliminar.TextColor = Color.FromArgb("#DC2626");
        }

        bool esAdmin = (TxtDetalleRol.Text ?? string.Empty).Trim().Equals("Administrador", StringComparison.OrdinalIgnoreCase);
        var marcadas = _checksVistas.Where(x => x.Value.IsChecked).Select(x => x.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        EstablecerPermisosEnUI(marcadas, esAdmin);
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

    private async void OnEditarGuardarClicked(object? sender, EventArgs e)
    {
        if (_seleccionado is null)
        {
            return;
        }

        if (!_modoEdicion)
        {
            ConfigurarModoEdicion(true);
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
                UsuarioID = _seleccionado.UsuarioID,
                NombreUsuario = usuarioLogin,
                NombreCompleto = nombreCompleto,
                Rol = string.IsNullOrWhiteSpace(rol) ? "Vendedor" : rol,
                PermisosVistas = permisosJson,
                HorasTurno = horas,
                Clave = string.IsNullOrWhiteSpace(claveNueva) ? string.Empty : claveNueva,
                Estado = SwtDetalleEstado.IsToggled
            };

            using var scope = _scopeFactory.CreateScope();
            var service = scope.ServiceProvider.GetRequiredService<UsuarioService>();
            service.GuardarUsuario(entidad, esNuevo: false);

            ConfigurarModoEdicion(false);
            RefrescarFiltroRoles(PkrFiltroRol.SelectedItem?.ToString() ?? "Todos");
            CargarDatos();
            await DisplayAlertAsync("Guardado", "Datos y permisos actualizados correctamente.", "Aceptar");
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Error", ex.Message, "Aceptar");
        }
    }

    private async void OnCancelarEliminarClicked(object? sender, EventArgs e)
    {
        if (_seleccionado is null)
        {
            return;
        }

        if (_modoEdicion)
        {
            ConfigurarModoEdicion(false);
            MostrarDetalle(_seleccionado);
            return;
        }

        bool confirmar = await DisplayAlertAsync(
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
            RefrescarFiltroRoles(PkrFiltroRol.SelectedItem?.ToString() ?? "Todos");
            CargarDatos();
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("No se pudo eliminar", ex.Message, "Aceptar");
        }
    }

    private void OnRestablecerPermisosRolClicked(object? sender, EventArgs e)
    {
        string rol = (TxtDetalleRol.Text ?? string.Empty).Trim();
        var sugeridas = VistasSistema.ClavesPorDefectoSegunRol(rol);
        foreach (var par in _checksVistas)
        {
            par.Value.IsChecked = sugeridas.Contains(par.Key);
        }
    }

    private void OnTabInformacionClicked(object? sender, EventArgs e)
    {
        PanelTabInformacion.IsVisible = true;
        PanelTabPermisos.IsVisible = false;
        BtnTabInformacion.BackgroundColor = Color.FromArgb("#2563EB");
        BtnTabInformacion.TextColor = Colors.White;
        BtnTabPermisos.BackgroundColor = Color.FromArgb("#F1F5F9");
        BtnTabPermisos.TextColor = Color.FromArgb("#334155");
    }

    private void OnTabPermisosClicked(object? sender, EventArgs e)
    {
        PanelTabInformacion.IsVisible = false;
        PanelTabPermisos.IsVisible = true;
        BtnTabPermisos.BackgroundColor = Color.FromArgb("#2563EB");
        BtnTabPermisos.TextColor = Colors.White;
        BtnTabInformacion.BackgroundColor = Color.FromArgb("#F1F5F9");
        BtnTabInformacion.TextColor = Color.FromArgb("#334155");
    }

    private async void OnNuevoUsuarioClicked(object? sender, EventArgs e)
    {
        if (_modoEdicion)
        {
            return;
        }

        string login = await DisplayPromptAsync("Nuevo Usuario", "Nombre de usuario (login):", "Siguiente", "Cancelar");
        if (string.IsNullOrWhiteSpace(login))
        {
            return;
        }

        string nombre = await DisplayPromptAsync("Nuevo Usuario", "Nombre completo:", "Siguiente", "Cancelar") ?? login;
        string clave = await DisplayPromptAsync("Nuevo Usuario", "Contraseña inicial:", "Crear", "Cancelar") ?? string.Empty;
        if (string.IsNullOrWhiteSpace(clave))
        {
            await DisplayAlertAsync("Validación", "La contraseña inicial es obligatoria.", "Aceptar");
            return;
        }

        try
        {
            var nuevo = new Usuario
            {
                NombreUsuario = login.Trim(),
                NombreCompleto = nombre.Trim(),
                Clave = clave,
                Rol = "Vendedor",
                PermisosVistas = UsuarioService.SerializarVistas(new[] { "VENTAS" }),
                HorasTurno = 9,
                Estado = true
            };

            using var scope = _scopeFactory.CreateScope();
            var service = scope.ServiceProvider.GetRequiredService<UsuarioService>();
            service.GuardarUsuario(nuevo, esNuevo: true);

            RefrescarFiltroRoles(PkrFiltroRol.SelectedItem?.ToString() ?? "Todos");
            CargarDatos();
            await DisplayAlertAsync("Creado", "Usuario creado. Selecciona su fila y pulsa Editar para ajustar cargo, horas o vistas.", "Aceptar");
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Error", ex.Message, "Aceptar");
        }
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