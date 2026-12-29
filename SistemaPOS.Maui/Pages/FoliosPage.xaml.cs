using Microsoft.Extensions.DependencyInjection;
using SistemaPOS.Core.Models;
using SistemaPOS.Core.Services;
using SistemaPOS.Maui.Helpers;

namespace SistemaPOS.Maui.Pages;

public sealed class FolioFilaVm
{
    public required Folio Origen { get; init; }
    public int FolioID => Origen.FolioID;
    public string Documento => Origen.Documento;
    public string SubtituloInfo => string.IsNullOrWhiteSpace(Origen.Observacion)
        ? $"Código SII {Origen.TipoDocumento}"
        : $"Código SII {Origen.TipoDocumento} • {Origen.Observacion}";
    public string RangoTexto => $"{Origen.Desde:N0} – {Origen.Hasta:N0}";
    public string FechaTexto => $"Aut: {Origen.FechaAutorizacion:dd/MM/yyyy}";
    public string ProximoTexto => Origen.ProximoFolio > 0 ? Origen.ProximoFolio.ToString("N0") : "-";
    public string DisponiblesTexto => $"{Origen.Disponibles:N0} / {Origen.TotalRango:N0}";
    public string UsadosTexto => Origen.Consumidos.ToString("N0");

    public Color DisponiblesColor => Origen.Disponibles switch
    {
        <= 0 => Color.FromArgb("#EF4444"),
        <= 25 => Color.FromArgb("#D97706"),
        _ => Color.FromArgb("#10B981")
    };

    public string EstadoTexto => Origen.EstaAgotado
        ? "AGOTADO"
        : (Origen.Activo ? "ACTIVO" : "INACTIVO");

    public Color EstadoFondoColor => Origen.EstaAgotado
        ? Color.FromArgb("#FEE2E2")
        : (Origen.Activo ? Color.FromArgb("#DCFCE7") : Color.FromArgb("#E2E8F0"));

    public Color EstadoTextoColor => Origen.EstaAgotado
        ? Color.FromArgb("#B91C1C")
        : (Origen.Activo ? Color.FromArgb("#15803D") : Color.FromArgb("#475569"));
}

public partial class FoliosPage : ContentPage
{
    private static readonly (int Codigo, string Etiqueta)[] TiposDocumentoSii =
    [
        (39, "39 - Boleta Electrónica"),
        (33, "33 - Factura Electrónica"),
        (52, "52 - Guía de Despacho Electrónica"),
        (61, "61 - Nota de Crédito Electrónica"),
        (56, "56 - Nota de Débito Electrónica"),
        (52, "52 - Guía de Despacho Electrónica")
    ];

    private readonly Usuario? _usuarioActual;
    private readonly List<FolioFilaVm> _foliosVisibles = [];
    private Folio? _seleccionado;
    private bool _modoCreacion;
    private bool _modoEdicion;
    private bool _inicializandoFiltros;

    public FoliosPage(Usuario? usuario = null)
    {
        _usuarioActual = usuario;
        InitializeComponent();
        InicializarSelectores();
        ConfigurarModoFormulario(activar: false, esCreacion: false);
        MostrarDetalle(null);
    }

    private void InicializarSelectores()
    {
        _inicializandoFiltros = true;

        var filtros = new List<string> { "Todos los documentos" };
        filtros.AddRange(TiposDocumentoSii.Select(t => t.Etiqueta));
        PkrFiltroTipo.ItemsSource = filtros;
        PkrFiltroTipo.SelectedIndex = 0;

        PkrFormTipo.ItemsSource = TiposDocumentoSii.Select(t => t.Etiqueta).ToList();
        PkrFormTipo.SelectedIndex = 0;

        _inicializandoFiltros = false;
    }

    public async Task CargarDatosAsync()
    {
        try
        {
            var services = Application.Current?.Handler?.MauiContext?.Services
                ?? IPlatformApplication.Current?.Services;
            var scopeFactory = services?.GetService<IServiceScopeFactory>();
            if (scopeFactory is null)
                return;

            int? tipoFiltro = PkrFiltroTipo.SelectedIndex > 0
                ? TiposDocumentoSii[PkrFiltroTipo.SelectedIndex - 1].Codigo
                : null;

            using var scope = scopeFactory.CreateScope();
            var folioService = scope.ServiceProvider.GetRequiredService<FolioService>();

            var todos = await folioService.ObtenerFoliosAsync();
            ActualizarKpis(todos);

            var filtrados = await folioService.ObtenerFoliosAsync(tipoFiltro, TxtBuscar.Text);
            _foliosVisibles.Clear();
            foreach (var f in filtrados)
                _foliosVisibles.Add(new FolioFilaVm { Origen = f });

            CvFolios.ItemsSource = null;
            CvFolios.ItemsSource = _foliosVisibles;
            LblPieGrilla.Text = $"Mostrando {_foliosVisibles.Count} rango(s)";

            if (_seleccionado is not null)
            {
                var reSeleccion = _foliosVisibles.FirstOrDefault(x => x.FolioID == _seleccionado.FolioID);
                if (reSeleccion is not null)
                {
                    CvFolios.SelectedItem = reSeleccion;
                    MostrarDetalle(reSeleccion.Origen);
                }
                else
                {
                    MostrarDetalle(null);
                }
            }
        }
        catch (Exception ex)
        {
            var pagina = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
            await pagina.DisplayAlertAsync("Control de Folios", $"Error al cargar folios: {ex.Message}", "Aceptar");
        }
    }

    private void ActualizarKpis(List<Folio> todos)
    {
        LblDispBoletas.Text = todos.Where(f => f.TipoDocumento == 39 && f.Activo).Sum(f => f.Disponibles).ToString("N0");
        LblDispFacturas.Text = todos.Where(f => f.TipoDocumento == 33 && f.Activo).Sum(f => f.Disponibles).ToString("N0");
        LblDispNotasCredito.Text = todos.Where(f => f.TipoDocumento == 61 && f.Activo).Sum(f => f.Disponibles).ToString("N0");
        LblRangosActivos.Text = todos.Count(f => f.Activo && !f.EstaAgotado).ToString("N0");
    }

    private void MostrarDetalle(Folio? folio)
    {
        _seleccionado = folio;
        LblErrorForm.IsVisible = false;

        if (folio is null)
        {
            LblTituloDetalle.Text = "Detalles del Rango CAF";
            LblSubtituloDetalle.Text = "Selecciona un rango o crea uno nuevo";
            PkrFormTipo.SelectedIndex = 0;
            TxtDesde.Text = string.Empty;
            TxtHasta.Text = string.Empty;
            TxtUltimoUsado.Text = "0";
            DpAutorizacion.Date = DateTime.Today;
            TxtObservacion.Text = string.Empty;
            SwActivo.IsToggled = true;
            RecalcularVistaPrevia();
            ConfigurarModoFormulario(activar: false, esCreacion: false);
            return;
        }

        LblTituloDetalle.Text = folio.Documento;
        LblSubtituloDetalle.Text = $"Rango {folio.Desde:N0} – {folio.Hasta:N0}";

        int idxTipo = Array.FindIndex(TiposDocumentoSii, t => t.Codigo == folio.TipoDocumento);
        PkrFormTipo.SelectedIndex = idxTipo >= 0 ? idxTipo : 0;

        TxtDesde.Text = folio.Desde.ToString();
        TxtHasta.Text = folio.Hasta.ToString();
        TxtUltimoUsado.Text = folio.UltimoUsado.ToString();
        DpAutorizacion.Date = folio.FechaAutorizacion;
        TxtObservacion.Text = folio.Observacion ?? string.Empty;
        SwActivo.IsToggled = folio.Activo;

        RecalcularVistaPrevia();
        ConfigurarModoFormulario(activar: false, esCreacion: false);
    }

    private void ConfigurarModoFormulario(bool activar, bool esCreacion)
    {
        _modoEdicion = activar && !esCreacion;
        _modoCreacion = activar && esCreacion;

        PkrFormTipo.IsEnabled = activar;
        TxtDesde.IsEnabled = activar;
        TxtHasta.IsEnabled = activar;
        TxtUltimoUsado.IsEnabled = activar;
        DpAutorizacion.IsEnabled = activar;
        TxtObservacion.IsEnabled = activar;
        SwActivo.IsEnabled = activar;

        OverlayGrillaBloqueada.IsVisible = activar;
        BtnNuevoRango.IsEnabled = !activar;

        if (activar)
        {
            BtnEditarGuardar.Text = "Guardar";
            BtnEditarGuardar.ImageSource = CrearIconoBoton(IconosPos.Guardar, Colors.White, Colors.White);
            BtnEditarGuardar.TextColor = Colors.White;
            BtnEditarGuardar.BackgroundColor = Color.FromArgb("#10B981");
            BtnEditarGuardar.IsEnabled = true;
            BtnEditarGuardar.Opacity = 1.0;

            BtnCancelarEliminar.Text = "Cancelar";
            BtnCancelarEliminar.ImageSource = CrearIconoBoton(IconosPos.Cancelar, Color.FromArgb("#475569"), Color.FromArgb("#E2E8F0"));
            BtnCancelarEliminar.SetAppThemeColor(Button.TextColorProperty, Color.FromArgb("#475569"), Color.FromArgb("#E2E8F0"));
            BtnCancelarEliminar.SetAppThemeColor(Button.BackgroundColorProperty, Color.FromArgb("#E2E8F0"), Color.FromArgb("#334155"));
            BtnCancelarEliminar.IsEnabled = true;
            BtnCancelarEliminar.Opacity = 1.0;
        }
        else
        {
            bool haySeleccion = _seleccionado is not null;

            BtnEditarGuardar.Text = "Editar";
            BtnEditarGuardar.ImageSource = CrearIconoBoton(IconosPos.Editar, Color.FromArgb("#1D4ED8"), Color.FromArgb("#93C5FD"));
            BtnEditarGuardar.SetAppThemeColor(Button.TextColorProperty, Color.FromArgb("#1D4ED8"), Color.FromArgb("#93C5FD"));
            BtnEditarGuardar.SetAppThemeColor(Button.BackgroundColorProperty, Color.FromArgb("#EFF6FF"), Color.FromArgb("#172554"));
            BtnEditarGuardar.IsEnabled = haySeleccion;
            BtnEditarGuardar.Opacity = haySeleccion ? 1.0 : 0.45;

            BtnCancelarEliminar.Text = "Eliminar";
            BtnCancelarEliminar.ImageSource = CrearIconoBoton(IconosPos.Eliminar, Color.FromArgb("#DC2626"), Color.FromArgb("#FCA5A5"));
            BtnCancelarEliminar.SetAppThemeColor(Button.TextColorProperty, Color.FromArgb("#DC2626"), Color.FromArgb("#FCA5A5"));
            BtnCancelarEliminar.SetAppThemeColor(Button.BackgroundColorProperty, Color.FromArgb("#FEE2E2"), Color.FromArgb("#450A0A"));
            BtnCancelarEliminar.IsEnabled = haySeleccion;
            BtnCancelarEliminar.Opacity = haySeleccion ? 1.0 : 0.45;
        }
    }

    private static FontImageSource CrearIconoBoton(string glyph, Color lightColor, Color darkColor)
    {
        var icon = new FontImageSource
        {
            FontFamily = IconosPos.FontFamily,
            Glyph = glyph,
            Size = 15
        };
        icon.SetAppThemeColor(FontImageSource.ColorProperty, lightColor, darkColor);
        return icon;
    }

    private void OnRangoNumericoChanged(object? sender, TextChangedEventArgs e)
    {
        RecalcularVistaPrevia();
    }

    private void RecalcularVistaPrevia()
    {
        int.TryParse(TxtDesde.Text, out int desde);
        int.TryParse(TxtHasta.Text, out int hasta);
        int.TryParse(TxtUltimoUsado.Text, out int ultimo);

        var temp = new Folio
        {
            Desde = desde,
            Hasta = hasta,
            UltimoUsado = ultimo
        };

        LblCalcTotal.Text = temp.TotalRango.ToString("N0");
        LblCalcDisponibles.Text = temp.Disponibles.ToString("N0");
        LblCalcProximo.Text = temp.ProximoFolio > 0 ? temp.ProximoFolio.ToString("N0") : "-";
    }

    private void OnNuevoRangoClicked(object? sender, EventArgs e)
    {
        CvFolios.SelectedItem = null;
        _seleccionado = null;
        LblErrorForm.IsVisible = false;

        LblTituloDetalle.Text = "Nuevo Rango CAF";
        LblSubtituloDetalle.Text = "Ingresa los folios autorizados por el SII";

        PkrFormTipo.SelectedIndex = 0;
        TxtDesde.Text = string.Empty;
        TxtHasta.Text = string.Empty;
        TxtUltimoUsado.Text = "0";
        DpAutorizacion.Date = DateTime.Today;
        TxtObservacion.Text = string.Empty;
        SwActivo.IsToggled = true;
        RecalcularVistaPrevia();

        ConfigurarModoFormulario(activar: true, esCreacion: true);
    }

    private async void OnEditarGuardarClicked(object? sender, EventArgs e)
    {
        if (!_modoEdicion && !_modoCreacion)
        {
            if (_seleccionado is null)
                return;

            ConfigurarModoFormulario(activar: true, esCreacion: false);
            return;
        }

        await GuardarFormularioAsync();
    }

    private async void OnCancelarEliminarClicked(object? sender, EventArgs e)
    {
        if (_modoEdicion || _modoCreacion)
        {
            MostrarDetalle(_seleccionado);
            return;
        }

        if (_seleccionado is null)
            return;

        var pagina = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
        bool confirmar = await pagina.DisplayAlertAsync(
            "Eliminar Rango",
            $"¿Deseas eliminar el rango {_seleccionado.Desde:N0} – {_seleccionado.Hasta:N0} de {_seleccionado.Documento}?",
            "Sí, eliminar",
            "Cancelar");

        if (!confirmar)
            return;

        try
        {
            var services = Application.Current?.Handler?.MauiContext?.Services
                ?? IPlatformApplication.Current?.Services;
            var scopeFactory = services?.GetService<IServiceScopeFactory>();
            if (scopeFactory is null)
                return;

            using var scope = scopeFactory.CreateScope();
            var folioService = scope.ServiceProvider.GetRequiredService<FolioService>();
            await folioService.EliminarRangoAsync(_seleccionado.FolioID);

            _seleccionado = null;
            await CargarDatosAsync();
            MostrarDetalle(null);
        }
        catch (Exception ex)
        {
            await pagina.DisplayAlertAsync("Control de Folios", ex.Message, "Aceptar");
        }
    }

    private async Task GuardarFormularioAsync()
    {
        LblErrorForm.IsVisible = false;

        if (!int.TryParse(TxtDesde.Text, out int desde) || !int.TryParse(TxtHasta.Text, out int hasta))
        {
            LblErrorForm.Text = "Ingresa números enteros válidos para 'Desde' y 'Hasta'.";
            LblErrorForm.IsVisible = true;
            return;
        }

        int ultimo = 0;
        if (!string.IsNullOrWhiteSpace(TxtUltimoUsado.Text) && !int.TryParse(TxtUltimoUsado.Text, out ultimo))
        {
            LblErrorForm.Text = "El campo 'Último Folio Usado' debe ser numérico.";
            LblErrorForm.IsVisible = true;
            return;
        }

        int idx = PkrFormTipo.SelectedIndex >= 0 ? PkrFormTipo.SelectedIndex : 0;
        int tipoDocumento = TiposDocumentoSii[idx].Codigo;

        var modelo = new Folio
        {
            FolioID = _modoCreacion ? 0 : (_seleccionado?.FolioID ?? 0),
            TipoDocumento = tipoDocumento,
            Desde = desde,
            Hasta = hasta,
            UltimoUsado = ultimo,
            FechaAutorizacion = DpAutorizacion.Date ?? DateTime.Today,
            Activo = SwActivo.IsToggled,
            Observacion = TxtObservacion.Text
        };

        try
        {
            var services = Application.Current?.Handler?.MauiContext?.Services
                ?? IPlatformApplication.Current?.Services;
            var scopeFactory = services?.GetService<IServiceScopeFactory>();
            if (scopeFactory is null)
                return;

            using var scope = scopeFactory.CreateScope();
            var folioService = scope.ServiceProvider.GetRequiredService<FolioService>();
            var guardado = await folioService.GuardarRangoAsync(modelo);

            _seleccionado = guardado;
            await CargarDatosAsync();
            MostrarDetalle(guardado);
        }
        catch (Exception ex)
        {
            LblErrorForm.Text = ex.Message;
            LblErrorForm.IsVisible = true;
        }
    }

    private void OnFolioSeleccionadoChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_modoEdicion || _modoCreacion)
            return;

        if (e.CurrentSelection.FirstOrDefault() is FolioFilaVm fila)
            MostrarDetalle(fila.Origen);
        else
            MostrarDetalle(null);
    }

    private async void OnFiltroChanged(object? sender, TextChangedEventArgs e)
    {
        if (_inicializandoFiltros)
            return;

        await CargarDatosAsync();
    }

    private async void OnFiltroSelectChanged(object? sender, EventArgs e)
    {
        if (_inicializandoFiltros)
            return;

        await CargarDatosAsync();
    }

    private async void OnRecargarClicked(object? sender, EventArgs e)
    {
        await CargarDatosAsync();
    }
}
