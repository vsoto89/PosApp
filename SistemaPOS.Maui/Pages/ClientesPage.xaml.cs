using SistemaPOS.Core.Helpers;
using SistemaPOS.Core.Models;
using SistemaPOS.Core.Services;

namespace SistemaPOS.Maui.Pages;

public partial class ClientesPage : ContentPage
{
    private sealed record ClienteVm(Cliente Origen)
    {
        public string Rut => Origen.Rut;
        public string Nombre => Origen.Nombre;
        public bool TieneCredito => Origen.TieneCredito;
        public string CreditoBadge => $"Crédito {MonedaHelper.Formatear(Origen.LimiteCredito, conSigno: true)} · {Origen.DiasPlazo}d";
        public string EstadoTexto => Origen.Activo ? "Activo" : "Inactivo";
        public Color EstadoBg => Origen.Activo ? Color.FromArgb("#DCFCE7") : Color.FromArgb("#FEE2E2");
        public Color EstadoTextColor => Origen.Activo ? Color.FromArgb("#166534") : Color.FromArgb("#B91C1C");

        public string Subtitulo
        {
            get
            {
                var partes = new List<string>();
                if (!string.IsNullOrWhiteSpace(Origen.Giro))
                    partes.Add(Origen.Giro);
                if (!string.IsNullOrWhiteSpace(Origen.Comuna))
                    partes.Add(Origen.Comuna);
                if (!string.IsNullOrWhiteSpace(Origen.Telefono))
                    partes.Add(Origen.Telefono);
                return partes.Count > 0 ? string.Join(" · ", partes) : "Sin datos adicionales";
            }
        }
    }

    private const int TamanoPagina = 100;
    private readonly Usuario? _usuarioActual;
    private readonly IServiceProvider? _services;
    private Cliente? _clienteEditando;
    private int _limiteActual = TamanoPagina;
    private bool _modoEdicion;
    private bool _modoCreacion;
    private bool _enModoFormulario => _modoEdicion || _modoCreacion;
    private bool _formateandoRut;
    private bool _formateandoTelefono;
    private bool _formateandoCredito;
    private bool _cargando;

    public ClientesPage(Usuario? usuario = null)
    {
        _usuarioActual = usuario;
        _services = Application.Current?.Handler?.MauiContext?.Services
            ?? IPlatformApplication.Current?.Services;

        InitializeComponent();
        PkrFiltroEstado.ItemsSource = new List<string> { "Activos", "Con Crédito", "Inactivos", "Todos" };
        PkrFiltroEstado.SelectedIndex = 0;
        ConfigurarModoFormulario(activar: false, esCreacion: false);
    }

    public async Task CargarDatosAsync()
    {
        if (_services is null || _cargando)
            return;

        _cargando = true;
        try
        {
            using var scope = _services.CreateScope();
            var clienteService = scope.ServiceProvider.GetRequiredService<ClienteService>();

            var cfgService = scope.ServiceProvider.GetRequiredService<ConfiguracionService>();
            var cfg = await cfgService.ObtenerConfiguracionAsync();
            var nombresListas = ListaPrecioHelper.ObtenerNombresListas(cfg);
            int cantListas = Math.Clamp(cfg.CantidadListasPrecios, 1, ListaPrecioHelper.MaxListas);
            var opcionesListas = Enumerable.Range(1, cantListas)
                .Select(n => $"Lista {n} · {nombresListas[n - 1]}")
                .ToList();
            int selListaIdx = PkrListaPrecio.SelectedIndex;
            PkrListaPrecio.ItemsSource = opcionesListas;
            PkrListaPrecio.SelectedIndex = selListaIdx >= 0 && selListaIdx < opcionesListas.Count ? selListaIdx : 0;

            var todos = await clienteService.ObtenerClientesAsync(soloActivos: null);
            LblKpiTotal.Text = todos.Count.ToString();
            LblKpiActivos.Text = todos.Count(c => c.Activo).ToString();
            LblKpiConCredito.Text = todos.Count(c => c.Activo && c.TieneCredito).ToString();

            bool? soloActivos = PkrFiltroEstado.SelectedIndex switch
            {
                0 or 1 => true,
                2 => false,
                _ => null
            };

            string filtroTexto = TxtBuscar.Text ?? string.Empty;
            bool esSoloCredito = PkrFiltroEstado.SelectedIndex == 1;
            var filtrados = esSoloCredito
                ? await clienteService.ObtenerClientesAsync(soloActivos, filtroTexto)
                : await clienteService.ObtenerClientesAsync(soloActivos, filtroTexto, _limiteActual + 1);

            if (esSoloCredito)
                filtrados = filtrados.Where(c => c.TieneCredito).ToList();

            bool hayMas = filtrados.Count > _limiteActual;
            if (hayMas)
                filtrados = filtrados.Take(_limiteActual).ToList();

            LstClientes.ItemsSource = filtrados.Select(c => new ClienteVm(c)).ToList();
            LblContador.Text = $"Mostrando {filtrados.Count} cliente(s)";
            BtnCargarMas.IsVisible = hayMas;
        }
        catch (Exception ex)
        {
            var pagina = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
            await pagina.DisplayAlertAsync("Clientes", $"No se pudieron cargar los clientes: {ex.Message}", "Aceptar");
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

    private void OnFiltroEstadoChanged(object? sender, EventArgs e)
    {
        _limiteActual = TamanoPagina;
        _ = CargarDatosAsync();
    }

    private void OnRecargarClicked(object? sender, EventArgs e)
    {
        _ = CargarDatosAsync();
    }

    private void OnCargarMasClicked(object? sender, EventArgs e)
    {
        _limiteActual += TamanoPagina;
        _ = CargarDatosAsync();
    }

    private void OnClienteSeleccionadoChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not ClienteVm vm)
            return;

        CargarEnFormulario(vm.Origen);
        ConfigurarModoFormulario(activar: false, esCreacion: false);
    }

    private void CargarEnFormulario(Cliente cliente)
    {
        _clienteEditando = cliente;

        _formateandoRut = true;
        TxtRut.Text = cliente.Rut;
        _formateandoRut = false;
        ActualizarFeedbackRut(cliente.Rut);

        TxtNombre.Text = cliente.Nombre;
        TxtGiro.Text = cliente.Giro;
        TxtDireccion.Text = cliente.Direccion;
        TxtComuna.Text = cliente.Comuna;

        _formateandoTelefono = true;
        TxtTelefono.Text = cliente.Telefono;
        _formateandoTelefono = false;

        TxtEmail.Text = cliente.Email;

        SwTieneCredito.IsToggled = cliente.TieneCredito;
        _formateandoCredito = true;
        TxtLimiteCredito.Text = cliente.LimiteCredito > 0
            ? MonedaHelper.Formatear(cliente.LimiteCredito, conSigno: false)
            : string.Empty;
        _formateandoCredito = false;
        TxtDiasPlazo.Text = (cliente.DiasPlazo > 0 ? cliente.DiasPlazo : 30).ToString();
        if (PkrListaPrecio.ItemsSource is IList<string> listas && listas.Count > 0)
        {
            int idxLista = Math.Clamp(cliente.ListaPrecioAsignada - 1, 0, listas.Count - 1);
            PkrListaPrecio.SelectedIndex = idxLista;
        }
    }

    private void ConfigurarModoFormulario(bool activar, bool esCreacion)
    {
        _modoEdicion = activar && !esCreacion;
        _modoCreacion = activar && esCreacion;

        BtnNuevo.IsEnabled = !activar;
        BtnNuevo.Opacity = activar ? 0.45 : 1;

        TxtRut.IsEnabled = activar;
        TxtNombre.IsEnabled = activar;
        TxtGiro.IsEnabled = activar;
        TxtDireccion.IsEnabled = activar;
        TxtComuna.IsEnabled = activar;
        TxtTelefono.IsEnabled = activar;
        TxtEmail.IsEnabled = activar;
        SwTieneCredito.IsEnabled = activar;
        TxtLimiteCredito.IsEnabled = activar && SwTieneCredito.IsToggled;
        PkrListaPrecio.IsEnabled = activar;
        ActualizarEstadoControlesPlazo();

        if (_modoCreacion)
        {
            LblTituloForm.Text = "Registrar Cliente";
            LblSubtituloForm.Text = "Completa los datos del nuevo cliente";
        }
        else if (_modoEdicion && _clienteEditando is not null)
        {
            LblTituloForm.Text = $"Editando: {_clienteEditando.Nombre}";
            LblSubtituloForm.Text = "Modifica los datos y presiona Guardar";
        }
        else if (_clienteEditando is not null)
        {
            LblTituloForm.Text = _clienteEditando.Nombre;
            LblSubtituloForm.Text = "Presiona 'Editar' para modificar este cliente";
        }
        else
        {
            LblTituloForm.Text = "Detalles del Cliente";
            LblSubtituloForm.Text = "Selecciona un cliente o presiona '+ Nuevo Cliente'";
        }

        if (_enModoFormulario)
        {
            BtnEditarGuardar.Text = "Guardar";
            BtnEditarGuardar.BackgroundColor = Color.FromArgb("#10B981");
            BtnEditarGuardar.TextColor = Colors.White;
            BtnEditarGuardar.IsEnabled = true;
            BtnEditarGuardar.Opacity = 1;

            BtnCancelarEliminar.Text = "Cancelar";
            BtnCancelarEliminar.SetAppThemeColor(Button.BackgroundColorProperty, Color.FromArgb("#E2E8F0"), Color.FromArgb("#1E293B"));
            BtnCancelarEliminar.SetAppThemeColor(Button.TextColorProperty, Color.FromArgb("#0F172A"), Color.FromArgb("#F1F5F9"));
            BtnCancelarEliminar.IsEnabled = true;
            BtnCancelarEliminar.Opacity = 1;
        }
        else
        {
            bool tieneSeleccion = _clienteEditando is not null;
            BtnEditarGuardar.Text = "Editar";
            BtnEditarGuardar.SetAppThemeColor(Button.BackgroundColorProperty, Color.FromArgb("#EFF6FF"), Color.FromArgb("#172554"));
            BtnEditarGuardar.SetAppThemeColor(Button.TextColorProperty, Color.FromArgb("#1D4ED8"), Color.FromArgb("#93C5FD"));
            BtnEditarGuardar.IsEnabled = tieneSeleccion;
            BtnEditarGuardar.Opacity = tieneSeleccion ? 1 : 0.45;

            BtnCancelarEliminar.Text = _clienteEditando is { Activo: false } ? "Reactivar" : "Desactivar";
            BtnCancelarEliminar.SetAppThemeColor(Button.BackgroundColorProperty, Color.FromArgb("#FEE2E2"), Color.FromArgb("#450A0A"));
            BtnCancelarEliminar.SetAppThemeColor(Button.TextColorProperty, Color.FromArgb("#B91C1C"), Color.FromArgb("#FCA5A5"));
            BtnCancelarEliminar.IsEnabled = tieneSeleccion;
            BtnCancelarEliminar.Opacity = tieneSeleccion ? 1 : 0.45;
        }
    }

    private void OnNuevoClicked(object? sender, EventArgs e)
    {
        LimpiarCamposFormulario();
        ConfigurarModoFormulario(activar: true, esCreacion: true);
        TxtRut.Focus();
    }

    private void LimpiarCamposFormulario()
    {
        _clienteEditando = null;
        LstClientes.SelectedItem = null;

        _formateandoRut = true;
        TxtRut.Text = string.Empty;
        _formateandoRut = false;
        LblEstadoRut.IsVisible = false;

        TxtNombre.Text = string.Empty;
        TxtGiro.Text = string.Empty;
        TxtDireccion.Text = string.Empty;
        TxtComuna.Text = string.Empty;
        TxtTelefono.Text = string.Empty;
        TxtEmail.Text = string.Empty;
        SwTieneCredito.IsToggled = false;
        TxtLimiteCredito.Text = string.Empty;
        TxtDiasPlazo.Text = "30";
        if (PkrListaPrecio.ItemsSource is IList<string> listas && listas.Count > 0)
            PkrListaPrecio.SelectedIndex = 0;
    }

    private void ActualizarEstadoControlesPlazo()
    {
        bool habilitado = _enModoFormulario && SwTieneCredito.IsToggled;
        TxtDiasPlazo.IsEnabled = habilitado;
        BtnPlazo7.IsEnabled = habilitado;
        BtnPlazo15.IsEnabled = habilitado;
        BtnPlazo30.IsEnabled = habilitado;
        BtnPlazo60.IsEnabled = habilitado;
    }

    private void OnTelefonoTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (_formateandoTelefono || sender is not Entry entry)
            return;

        _formateandoTelefono = true;
        try
        {
            string formateado = RutHelper.FormatearTelefonoEnVivo(entry.Text);
            if (entry.Text != formateado)
            {
                entry.Text = formateado;
                entry.Dispatcher.Dispatch(() =>
                {
                    entry.CursorPosition = formateado.Length;
                    entry.SelectionLength = 0;
                });
            }
        }
        finally
        {
            _formateandoTelefono = false;
        }
    }

    private void OnDiasPlazoTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (sender is not Entry entry)
            return;

        string soloDigitos = new string((entry.Text ?? string.Empty).Where(char.IsDigit).ToArray());
        if (entry.Text != soloDigitos)
            entry.Text = soloDigitos;
    }

    private void OnPlazoRapidoClicked(object? sender, EventArgs e)
    {
        if (sender is not Button btn)
            return;

        string digitos = new string((btn.Text ?? "30").Where(char.IsDigit).ToArray());
        if (!string.IsNullOrEmpty(digitos))
            TxtDiasPlazo.Text = digitos;
    }

    private void OnRutTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (_formateandoRut || sender is not Entry entry)
            return;

        _formateandoRut = true;
        try
        {
            string formateado = RutHelper.FormatearEnVivo(entry.Text);
            if (entry.Text != formateado)
            {
                entry.Text = formateado;
                entry.Dispatcher.Dispatch(() =>
                {
                    entry.CursorPosition = formateado.Length;
                    entry.SelectionLength = 0;
                });
            }

            ActualizarFeedbackRut(formateado);
        }
        finally
        {
            _formateandoRut = false;
        }
    }

    private void ActualizarFeedbackRut(string? rut)
    {
        string limpio = RutHelper.Limpiar(rut);
        if (limpio.Length < 8)
        {
            LblEstadoRut.IsVisible = false;
            return;
        }

        LblEstadoRut.IsVisible = true;
        if (RutHelper.EsValido(limpio))
        {
            LblEstadoRut.Text = "✓ RUT válido (Módulo 11)";
            LblEstadoRut.TextColor = Color.FromArgb("#10B981");
        }
        else
        {
            LblEstadoRut.Text = "✗ Dígito verificador inválido";
            LblEstadoRut.TextColor = Color.FromArgb("#EF4444");
        }
    }

    private void OnTieneCreditoToggled(object? sender, ToggledEventArgs e)
    {
        TxtLimiteCredito.IsEnabled = _enModoFormulario && e.Value;
        ActualizarEstadoControlesPlazo();
        if (!e.Value)
        {
            TxtLimiteCredito.Text = string.Empty;
            TxtDiasPlazo.Text = "30";
        }
    }

    private void OnLimiteCreditoChanged(object? sender, TextChangedEventArgs e)
    {
        if (_formateandoCredito || sender is not Entry entry)
            return;

        _formateandoCredito = true;
        try
        {
            string actual = entry.Text ?? string.Empty;
            if (string.IsNullOrWhiteSpace(actual))
            {
                entry.Text = string.Empty;
                return;
            }

            int valor = MonedaHelper.LimpiarEntero(actual);
            string formateado = valor == 0 && !actual.Any(char.IsDigit)
                ? string.Empty
                : MonedaHelper.Formatear(valor, conSigno: false);

            if (entry.Text != formateado)
            {
                entry.Text = formateado;
                entry.Dispatcher.Dispatch(() =>
                {
                    entry.CursorPosition = formateado.Length;
                    entry.SelectionLength = 0;
                });
            }
        }
        finally
        {
            _formateandoCredito = false;
        }
    }

    private async void OnEditarGuardarClicked(object? sender, EventArgs e)
    {
        if (!_enModoFormulario)
        {
            if (_clienteEditando is null)
                return;

            ConfigurarModoFormulario(activar: true, esCreacion: false);
            TxtNombre.Focus();
            return;
        }

        if (_services is null)
            return;

        var pagina = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
        try
        {
            var modelo = new Cliente
            {
                ClienteID = _modoCreacion ? 0 : (_clienteEditando?.ClienteID ?? 0),
                Rut = TxtRut.Text ?? string.Empty,
                Nombre = TxtNombre.Text ?? string.Empty,
                Giro = TxtGiro.Text ?? string.Empty,
                Direccion = TxtDireccion.Text ?? string.Empty,
                Comuna = TxtComuna.Text ?? string.Empty,
                Telefono = TxtTelefono.Text ?? string.Empty,
                Email = TxtEmail.Text ?? string.Empty,
                TieneCredito = SwTieneCredito.IsToggled,
                LimiteCredito = MonedaHelper.LimpiarEntero(TxtLimiteCredito.Text),
                DiasPlazo = int.TryParse(TxtDiasPlazo.Text, out int dias) && dias > 0 ? dias : 30,
                ListaPrecioAsignada = PkrListaPrecio.SelectedIndex >= 0 ? PkrListaPrecio.SelectedIndex + 1 : 1,
                Activo = _modoCreacion || (_clienteEditando?.Activo ?? true)
            };

            using var scope = _services.CreateScope();
            var clienteService = scope.ServiceProvider.GetRequiredService<ClienteService>();
            await clienteService.GuardarClienteAsync(modelo);

            LimpiarCamposFormulario();
            ConfigurarModoFormulario(activar: false, esCreacion: false);
            await CargarDatosAsync();
            await pagina.DisplayAlertAsync("Clientes", "Cliente guardado correctamente.", "Aceptar");
        }
        catch (Exception ex)
        {
            await pagina.DisplayAlertAsync("Clientes", ex.Message, "Aceptar");
        }
    }

    private async void OnCancelarEliminarClicked(object? sender, EventArgs e)
    {
        if (_enModoFormulario)
        {
            if (_modoCreacion)
            {
                LimpiarCamposFormulario();
            }
            else if (_clienteEditando is not null)
            {
                CargarEnFormulario(_clienteEditando);
            }

            ConfigurarModoFormulario(activar: false, esCreacion: false);
            return;
        }

        if (_clienteEditando is null || _services is null)
            return;

        var pagina = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
        bool nuevoEstado = !_clienteEditando.Activo;
        string accion = nuevoEstado ? "reactivar" : "desactivar";

        bool confirmar = await pagina.DisplayAlertAsync(
            "Confirmar",
            $"¿Deseas {accion} a {_clienteEditando.Nombre}?",
            "Sí",
            "Cancelar");

        if (!confirmar)
            return;

        try
        {
            using var scope = _services.CreateScope();
            var clienteService = scope.ServiceProvider.GetRequiredService<ClienteService>();
            await clienteService.CambiarEstadoAsync(_clienteEditando.ClienteID, nuevoEstado);

            LimpiarCamposFormulario();
            ConfigurarModoFormulario(activar: false, esCreacion: false);
            await CargarDatosAsync();
        }
        catch (Exception ex)
        {
            await pagina.DisplayAlertAsync("Clientes", ex.Message, "Aceptar");
        }
    }
}
