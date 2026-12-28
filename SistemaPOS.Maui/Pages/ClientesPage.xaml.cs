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
        public string CreditoBadge => $"Crédito {MonedaHelper.Formatear(Origen.LimiteCredito, conSigno: true)}";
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

    private readonly Usuario? _usuarioActual;
    private readonly IServiceProvider? _services;
    private Cliente? _clienteEditando;
    private bool _formateandoRut;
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
            var filtrados = await clienteService.ObtenerClientesAsync(soloActivos, filtroTexto);
            if (PkrFiltroEstado.SelectedIndex == 1)
                filtrados = filtrados.Where(c => c.TieneCredito).ToList();

            LstClientes.ItemsSource = filtrados.Select(c => new ClienteVm(c)).ToList();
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
        _ = CargarDatosAsync();
    }

    private void OnFiltroEstadoChanged(object? sender, EventArgs e)
    {
        _ = CargarDatosAsync();
    }

    private void OnClienteSeleccionadoChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not ClienteVm vm)
            return;

        CargarEnFormulario(vm.Origen);
    }

    private void CargarEnFormulario(Cliente cliente)
    {
        _clienteEditando = cliente;
        LblTituloForm.Text = $"Editar: {cliente.Nombre}";
        BtnGuardar.Text = "Actualizar Cliente";

        _formateandoRut = true;
        TxtRut.Text = cliente.Rut;
        _formateandoRut = false;

        TxtNombre.Text = cliente.Nombre;
        TxtGiro.Text = cliente.Giro;
        TxtDireccion.Text = cliente.Direccion;
        TxtComuna.Text = cliente.Comuna;
        TxtTelefono.Text = cliente.Telefono;
        TxtEmail.Text = cliente.Email;

        SwTieneCredito.IsToggled = cliente.TieneCredito;
        TxtLimiteCredito.IsEnabled = cliente.TieneCredito;
        _formateandoCredito = true;
        TxtLimiteCredito.Text = cliente.LimiteCredito > 0
            ? MonedaHelper.Formatear(cliente.LimiteCredito, conSigno: false)
            : string.Empty;
        _formateandoCredito = false;

        BtnCambiarEstado.IsVisible = true;
        BtnCambiarEstado.Text = cliente.Activo ? "Desactivar Cliente" : "Reactivar Cliente";
    }

    private void OnNuevoClicked(object? sender, EventArgs e)
    {
        LimpiarFormulario();
    }

    private void LimpiarFormulario()
    {
        _clienteEditando = null;
        LstClientes.SelectedItem = null;
        LblTituloForm.Text = "Nuevo Cliente";
        BtnGuardar.Text = "Guardar Cliente";
        BtnCambiarEstado.IsVisible = false;

        _formateandoRut = true;
        TxtRut.Text = string.Empty;
        _formateandoRut = false;

        TxtNombre.Text = string.Empty;
        TxtGiro.Text = string.Empty;
        TxtDireccion.Text = string.Empty;
        TxtComuna.Text = string.Empty;
        TxtTelefono.Text = string.Empty;
        TxtEmail.Text = string.Empty;
        SwTieneCredito.IsToggled = false;
        TxtLimiteCredito.IsEnabled = false;
        TxtLimiteCredito.Text = string.Empty;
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
        }
        finally
        {
            _formateandoRut = false;
        }
    }

    private void OnTieneCreditoToggled(object? sender, ToggledEventArgs e)
    {
        TxtLimiteCredito.IsEnabled = e.Value;
        if (!e.Value)
            TxtLimiteCredito.Text = string.Empty;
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

    private async void OnGuardarClicked(object? sender, EventArgs e)
    {
        if (_services is null)
            return;

        var pagina = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
        try
        {
            var modelo = new Cliente
            {
                ClienteID = _clienteEditando?.ClienteID ?? 0,
                Rut = TxtRut.Text ?? string.Empty,
                Nombre = TxtNombre.Text ?? string.Empty,
                Giro = TxtGiro.Text ?? string.Empty,
                Direccion = TxtDireccion.Text ?? string.Empty,
                Comuna = TxtComuna.Text ?? string.Empty,
                Telefono = TxtTelefono.Text ?? string.Empty,
                Email = TxtEmail.Text ?? string.Empty,
                TieneCredito = SwTieneCredito.IsToggled,
                LimiteCredito = MonedaHelper.LimpiarEntero(TxtLimiteCredito.Text),
                Activo = _clienteEditando?.Activo ?? true
            };

            using var scope = _services.CreateScope();
            var clienteService = scope.ServiceProvider.GetRequiredService<ClienteService>();
            await clienteService.GuardarClienteAsync(modelo);

            LimpiarFormulario();
            await CargarDatosAsync();
            await pagina.DisplayAlertAsync("Clientes", "Cliente guardado correctamente.", "Aceptar");
        }
        catch (Exception ex)
        {
            await pagina.DisplayAlertAsync("Clientes", ex.Message, "Aceptar");
        }
    }

    private async void OnCambiarEstadoClicked(object? sender, EventArgs e)
    {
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

            LimpiarFormulario();
            await CargarDatosAsync();
        }
        catch (Exception ex)
        {
            await pagina.DisplayAlertAsync("Clientes", ex.Message, "Aceptar");
        }
    }
}
