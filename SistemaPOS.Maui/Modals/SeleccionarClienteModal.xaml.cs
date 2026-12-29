using SistemaPOS.Core.Helpers;
using SistemaPOS.Core.Models;
using SistemaPOS.Core.Services;

namespace SistemaPOS.Maui.Modals;

public sealed record SeleccionClienteResultado(
    bool EsConsumidorFinal,
    Cliente? Cliente);

public partial class SeleccionarClienteModal : ContentPage
{
    private sealed record ClienteModalVm(Cliente Origen)
    {
        public string Nombre => Origen.Nombre;
        public string Rut => Origen.Rut;
        public string Subtitulo
        {
            get
            {
                var partes = new List<string>();
                if (!string.IsNullOrWhiteSpace(Origen.Giro))
                    partes.Add(Origen.Giro);
                if (!string.IsNullOrWhiteSpace(Origen.Comuna))
                    partes.Add(Origen.Comuna);
                if (Origen.TieneCredito)
                    partes.Add($"Crédito: {MonedaHelper.Formatear(Origen.LimiteCredito, conSigno: true)}");
                return partes.Count > 0 ? string.Join(" · ", partes) : "Sin giro/comuna registrada";
            }
        }
    }

    private readonly IServiceProvider _services;
    private readonly bool _permitirConsumidorFinal;
    private readonly TaskCompletionSource<SeleccionClienteResultado?> _tcs = new();
    private bool _formateandoRut;
    private bool _formateandoTelefono;
    private bool _cerrando;

    public SeleccionarClienteModal(IServiceProvider services, bool permitirConsumidorFinal = true)
    {
        InitializeComponent();
        _services = services;
        _permitirConsumidorFinal = permitirConsumidorFinal;
        BtnConsumidorFinal.IsVisible = permitirConsumidorFinal;

        if (!permitirConsumidorFinal)
        {
            LblSubtituloModal.Text = "La Factura Electrónica requiere seleccionar o crear un cliente con RUT";
        }

        _ = CargarClientesAsync();
    }

    public Task<SeleccionClienteResultado?> EsperarResultadoAsync() => _tcs.Task;

    protected override bool OnBackButtonPressed()
    {
        CerrarConResultado(null);
        return true;
    }

    private async Task CargarClientesAsync(string? filtro = null)
    {
        try
        {
            using var scope = _services.CreateScope();
            var clienteService = scope.ServiceProvider.GetRequiredService<ClienteService>();
            var clientes = await clienteService.ObtenerClientesAsync(soloActivos: true, filtro: filtro);
            LstClientesModal.ItemsSource = clientes.Select(c => new ClienteModalVm(c)).ToList();
        }
        catch
        {
            LstClientesModal.ItemsSource = Array.Empty<ClienteModalVm>();
        }
    }

    private void OnBuscarTextChanged(object? sender, TextChangedEventArgs e)
    {
        _ = CargarClientesAsync(e.NewTextValue);
    }

    private void OnClienteListaSeleccionado(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not ClienteModalVm vm)
            return;

        LstClientesModal.SelectedItem = null;
        Dispatcher.Dispatch(() => CerrarConResultado(new SeleccionClienteResultado(false, vm.Origen)));
    }

    private void OnConsumidorFinalClicked(object? sender, EventArgs e)
    {
        CerrarConResultado(new SeleccionClienteResultado(true, null));
    }

    private void OnMostrarCrearClicked(object? sender, EventArgs e)
    {
        PanelBuscar.IsVisible = false;
        PanelCrear.IsVisible = true;
        LblTituloModal.Text = "Nuevo Cliente";
        LblSubtituloModal.Text = "Se guardará en el maestro de clientes y quedará seleccionado";
        LblErrorCrear.IsVisible = false;
        TxtNuevoRut.Focus();
    }

    private void OnVolverBuscarClicked(object? sender, EventArgs e)
    {
        PanelCrear.IsVisible = false;
        PanelBuscar.IsVisible = true;
        LblTituloModal.Text = "Seleccionar Cliente";
        LblSubtituloModal.Text = _permitirConsumidorFinal
            ? "Busca un cliente registrado o crea uno nuevo al instante"
            : "La Factura Electrónica requiere seleccionar o crear un cliente con RUT";
    }

    private void OnNuevoRutTextChanged(object? sender, TextChangedEventArgs e)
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

    private void OnNuevoTelefonoTextChanged(object? sender, TextChangedEventArgs e)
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

    private async void OnGuardarYSeleccionarClicked(object? sender, EventArgs e)
    {
        LblErrorCrear.IsVisible = false;
        try
        {
            var nuevo = new Cliente
            {
                Rut = TxtNuevoRut.Text ?? string.Empty,
                Nombre = TxtNuevoNombre.Text ?? string.Empty,
                Giro = TxtNuevoGiro.Text ?? string.Empty,
                Direccion = TxtNuevaDireccion.Text ?? string.Empty,
                Comuna = TxtNuevaComuna.Text ?? string.Empty,
                Telefono = TxtNuevoTelefono.Text ?? string.Empty,
                Email = TxtNuevoEmail.Text ?? string.Empty
            };

            using var scope = _services.CreateScope();
            var clienteService = scope.ServiceProvider.GetRequiredService<ClienteService>();
            var guardado = await clienteService.GuardarClienteAsync(nuevo);

            CerrarConResultado(new SeleccionClienteResultado(false, guardado));
        }
        catch (Exception ex)
        {
            LblErrorCrear.Text = ex.Message;
            LblErrorCrear.IsVisible = true;
        }
    }

    private void OnCancelarClicked(object? sender, EventArgs e)
    {
        CerrarConResultado(null);
    }

    private async void CerrarConResultado(SeleccionClienteResultado? resultado)
    {
        if (_cerrando)
            return;
        _cerrando = true;

        try
        {
            var pagina = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
            if (pagina.Navigation.ModalStack.Count > 0)
                await pagina.Navigation.PopModalAsync();
        }
        finally
        {
            _tcs.TrySetResult(resultado);
        }
    }
}
