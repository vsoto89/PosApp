using System.Collections.ObjectModel;
using Microsoft.Extensions.DependencyInjection;
using SistemaPOS.Core.Helpers;
using SistemaPOS.Core.Models;
using SistemaPOS.Core.Services;

namespace SistemaPOS.Maui.Pages;

public sealed class CompraFilaVm
{
    public required Compra Origen { get; init; }
    public int CompraID => Origen.CompraID;
    public string FechaTexto => Origen.Fecha.ToString("dd/MM/yyyy");
    public string HoraTexto => Origen.Fecha.ToString("HH:mm");
    public string Documento => Origen.Documento;
    public string FolioTexto => Origen.FolioDocumento > 0 ? $"Folio N° {Origen.FolioDocumento}" : "Sin folio";
    public string ProveedorNombre => Origen.ProveedorNombre;
    public string SubtituloProveedor => string.IsNullOrWhiteSpace(Origen.ProveedorRut)
        ? (Origen.CategoriaGasto ?? Origen.FormaPago)
        : $"{Origen.ProveedorRut} • {Origen.FormaPago}";

    public bool EsGasto => string.Equals(Origen.TipoCompra, "Gasto", StringComparison.OrdinalIgnoreCase);
    public string TipoTexto => EsGasto ? (Origen.CategoriaGasto ?? "Gasto Interno") : "Mercadería";
    public Color TipoColor => EsGasto ? Color.FromArgb("#D97706") : Color.FromArgb("#2563EB");

    public string NetoFormateado => MonedaHelper.Formatear(Origen.Neto, conSigno: true);
    public string IvaFormateado => MonedaHelper.Formatear(Origen.Iva, conSigno: true);
    public string TotalFormateado => MonedaHelper.Formatear(Origen.Total, conSigno: true);
    public string EstadoTexto => Origen.Estado.ToUpperInvariant();

    public Color EstadoFondoColor => string.Equals(Origen.Estado, "Anulada", StringComparison.OrdinalIgnoreCase)
        ? Color.FromArgb("#FEE2E2")
        : Color.FromArgb("#DCFCE7");

    public Color EstadoTextoColor => string.Equals(Origen.Estado, "Anulada", StringComparison.OrdinalIgnoreCase)
        ? Color.FromArgb("#B91C1C")
        : Color.FromArgb("#15803D");
}

public sealed class CompraDetalleVm
{
    public required CompraDetalle Origen { get; init; }
    public string Descripcion => Origen.Descripcion;
    public string CantidadTexto => string.Equals(Origen.Unidad, "gr", StringComparison.OrdinalIgnoreCase)
        ? (Origen.Cantidad >= 1000 ? $"{Origen.Cantidad / 1000m:0.###} Kg" : $"{Origen.Cantidad} g")
        : $"{Origen.Cantidad}x";
    public string SubtotalFormateado => MonedaHelper.Formatear(Origen.SubTotalNeto, conSigno: true);
}

public sealed class SugerenciaProdCompraVm
{
    public required Producto Origen { get; init; }
    public string Nombre => Origen.Nombre;
    public string StockTexto => Origen.EsPesable
        ? $"Stock: {Origen.Stock / 1000.0:0.0} Kg"
        : $"Stock: {Origen.Stock} un.";
}

public sealed class ItemNuevoCompraVm
{
    public int ProductoID { get; init; }
    public string Descripcion { get; init; } = string.Empty;
    public int Cantidad { get; init; }
    public decimal CostoUnitarioNeto { get; init; }
    public int SubTotalNeto { get; init; }
    public string Unidad { get; init; } = "UN";

    public string DetalleLinea => string.Equals(Unidad, "gr", StringComparison.OrdinalIgnoreCase)
        ? $"{Cantidad} g × {CostoUnitarioNeto:0.##}/g"
        : $"{Cantidad} un. × {MonedaHelper.Formatear(CostoUnitarioNeto, conSigno: true)}";

    public string SubtotalFormateado => MonedaHelper.Formatear(SubTotalNeto, conSigno: true);
}

public partial class ComprasPage : ContentPage
{
    private static readonly (int Codigo, string Etiqueta, bool DefaultIva)[] TiposDocCompra =
    [
        (33, "33 - Factura Electrónica", true),
        (52, "52 - Guía de Despacho", true),
        (39, "39 - Boleta", true),
        (0, "0 - Comprobante Interno", false)
    ];

    private readonly Usuario? _usuarioActual;
    private readonly List<CompraFilaVm> _comprasVisibles = [];
    private readonly ObservableCollection<ItemNuevoCompraVm> _itemsNuevos = [];
    private List<Producto> _catalogoProductos = [];
    private Producto? _prodSeleccionado;
    private CompraFilaVm? _compraSeleccionada;
    private bool _esGastoForm;
    private bool _inicializando;
    private bool _formateandoMontoGasto;
    private bool _formateandoRut;

    public ComprasPage(Usuario? usuario = null)
    {
        _usuarioActual = usuario;
        InitializeComponent();
        CvItemsNuevos.ItemsSource = _itemsNuevos;
        InicializarSelectores();
        MostrarModoLectura(null);
    }

    private void InicializarSelectores()
    {
        _inicializando = true;

        PkrTipoFiltro.ItemsSource = new List<string>
        {
            "Todas las recepciones",
            "Mercadería (Inventario)",
            "Gastos Internos"
        };
        PkrTipoFiltro.SelectedIndex = 0;

        PkrEstadoFiltro.ItemsSource = new List<string> { "Todos los estados", "Recibidas", "Anuladas" };
        PkrEstadoFiltro.SelectedIndex = 0;

        PkrEditPago.ItemsSource = new List<string> { "Contado", "Transferencia", "Crédito 30 días", "Tarjeta" };
        PkrEditPago.SelectedIndex = 0;

        DpDesde.Date = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        DpHasta.Date = DateTime.Today;

        PkrFormDoc.ItemsSource = TiposDocCompra.Select(t => t.Etiqueta).ToList();
        PkrFormDoc.SelectedIndex = 0;

        PkrFormPago.ItemsSource = new List<string> { "Contado", "Crédito (Por Pagar)" };
        PkrFormPago.SelectedIndex = 0;

        PkrCategoriaGasto.ItemsSource = new List<string>
        {
            "Mantención / Reparación",
            "Personal / Cumpleaños",
            "Insumos de Oficina",
            "Equipos / Hardware",
            "Servicios Básicos",
            "Otros Gastos"
        };
        PkrCategoriaGasto.SelectedIndex = 0;

        _inicializando = false;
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

            DateTime desde = DpDesde.Date ?? DateTime.Today;
            DateTime hasta = DpHasta.Date ?? DateTime.Today;
            if (hasta < desde)
            {
                hasta = desde;
                _inicializando = true;
                DpHasta.Date = hasta;
                _inicializando = false;
            }

            string? tipoFiltro = PkrTipoFiltro.SelectedIndex switch
            {
                1 => "Mercaderia",
                2 => "Gasto",
                _ => null
            };

            string? estadoFiltro = PkrEstadoFiltro.SelectedIndex switch
            {
                1 => "Recibida",
                2 => "Anulada",
                _ => null
            };

            using var scope = scopeFactory.CreateScope();
            var compraService = scope.ServiceProvider.GetRequiredService<CompraService>();
            var productoService = scope.ServiceProvider.GetRequiredService<ProductoService>();

            var compras = await compraService.ObtenerComprasAsync(desde, hasta, tipoFiltro, TxtBuscar.Text, estadoFiltro);
            _catalogoProductos = await productoService.ObtenerProductosActivosAsync();

            _comprasVisibles.Clear();
            foreach (var c in compras)
                _comprasVisibles.Add(new CompraFilaVm { Origen = c });

            CvCompras.ItemsSource = null;
            CvCompras.ItemsSource = _comprasVisibles;
            ActualizarKpis(compras);

            if (_compraSeleccionada is not null)
            {
                var reSel = _comprasVisibles.FirstOrDefault(x => x.CompraID == _compraSeleccionada.CompraID);
                if (reSel is not null)
                {
                    CvCompras.SelectedItem = reSel;
                    await CargarDetalleLecturaAsync(reSel);
                }
                else
                {
                    MostrarModoLectura(null);
                }
            }
        }
        catch (Exception ex)
        {
            var pagina = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
            await pagina.DisplayAlertAsync("Recepción de Compras", $"Error al cargar: {ex.Message}", "Aceptar");
        }
    }

    private void ActualizarKpis(List<Compra> compras)
    {
        var recibidas = compras.Where(c => !string.Equals(c.Estado, "Anulada", StringComparison.OrdinalIgnoreCase)).ToList();
        int merc = recibidas.Where(c => c.TipoCompra == "Mercaderia").Sum(c => c.Total);
        int gasto = recibidas.Where(c => c.TipoCompra == "Gasto").Sum(c => c.Total);
        int iva = recibidas.Sum(c => c.Iva);
        int total = recibidas.Sum(c => c.Total);

        LblKpiMercaderia.Text = MonedaHelper.Formatear(merc, conSigno: true);
        LblKpiGastos.Text = MonedaHelper.Formatear(gasto, conSigno: true);
        LblKpiIva.Text = MonedaHelper.Formatear(iva, conSigno: true);
        LblKpiTotal.Text = MonedaHelper.Formatear(total, conSigno: true);

        LblPieGrilla.Text = $"Mostrando {compras.Count} recepción(es)";
    }

    private void MostrarModoLectura(CompraFilaVm? fila)
    {
        PanelFormulario.IsVisible = false;
        PanelDerechoLectura.IsVisible = true;
        PanelGrilla.IsVisible = true;
        BtnNuevaRecepcion.IsEnabled = true;

        _compraSeleccionada = fila;
        if (fila is null)
        {
            LblLecturaSubtitulo.Text = "Selecciona una compra o crea una nueva";
            BadgeEstadoLectura.IsVisible = false;
            LblLecDoc.Text = "-";
            LblLecProveedor.Text = "-";
            LblLecTipo.Text = "-";
            LblLecPago.Text = "-";
            LblLecOperador.Text = "-";
            LblLecNeto.Text = "$ 0";
            LblLecIva.Text = "$ 0";
            LblLecTotal.Text = "$ 0";
            CvDetallesLectura.ItemsSource = null;
            BtnAnularCompra.IsEnabled = false;
            BtnAnularCompra.Opacity = 0.45;
            BtnEditarEncabezado.IsEnabled = false;
            BtnEditarEncabezado.Opacity = 0.45;
        }
        PanelLectura.IsVisible = true;
        PanelEditarEncabezado.IsVisible = false;
    }

    private async Task CargarDetalleLecturaAsync(CompraFilaVm fila)
    {
        MostrarModoLectura(fila);
        var c = fila.Origen;

        LblLecturaSubtitulo.Text = $"{fila.FechaTexto} {fila.HoraTexto}";
        LblLecDoc.Text = $"{c.Documento} {(c.FolioDocumento > 0 ? $"N° {c.FolioDocumento}" : "")}".Trim();
        LblLecProveedor.Text = string.IsNullOrWhiteSpace(c.ProveedorRut)
            ? c.ProveedorNombre
            : $"{c.ProveedorNombre} ({c.ProveedorRut})";
        LblLecTipo.Text = fila.TipoTexto;
        LblLecPago.Text = c.FormaPago;
        LblLecOperador.Text = c.UsuarioOperador;

        LblLecNeto.Text = fila.NetoFormateado;
        LblLecIva.Text = fila.IvaFormateado;
        LblLecTotal.Text = fila.TotalFormateado;

        BadgeEstadoLectura.BackgroundColor = fila.EstadoFondoColor;
        LblBadgeEstadoLectura.Text = fila.EstadoTexto;
        LblBadgeEstadoLectura.TextColor = fila.EstadoTextoColor;
        BadgeEstadoLectura.IsVisible = true;

        bool puedeAnular = string.Equals(c.Estado, "Recibida", StringComparison.OrdinalIgnoreCase);
        BtnAnularCompra.IsEnabled = puedeAnular;
        BtnAnularCompra.Opacity = puedeAnular ? 1.0 : 0.45;
        BtnEditarEncabezado.IsEnabled = puedeAnular;
        BtnEditarEncabezado.Opacity = puedeAnular ? 1.0 : 0.45;

        try
        {
            var services = Application.Current?.Handler?.MauiContext?.Services
                ?? IPlatformApplication.Current?.Services;
            var scopeFactory = services?.GetService<IServiceScopeFactory>();
            if (scopeFactory is null)
                return;

            using var scope = scopeFactory.CreateScope();
            var compraService = scope.ServiceProvider.GetRequiredService<CompraService>();
            var detalles = await compraService.ObtenerDetallesAsync(c.CompraID);

            CvDetallesLectura.ItemsSource = detalles
                .Select(d => new CompraDetalleVm { Origen = d })
                .ToList();
        }
        catch
        {
            CvDetallesLectura.ItemsSource = null;
        }
    }

    private void OnNuevaRecepcionClicked(object? sender, EventArgs e)
    {
        CvCompras.SelectedItem = null;
        _compraSeleccionada = null;
        _itemsNuevos.Clear();
        _prodSeleccionado = null;
        LblProdSeleccionado.Text = "Ningún producto seleccionado";
        TxtBuscarProd.Text = string.Empty;
        CvSugerenciasProd.IsVisible = false;
        TxtItemCantidad.Text = string.Empty;
        TxtItemCosto.Text = string.Empty;
        TxtFormFolio.Text = string.Empty;
        TxtFormRut.Text = string.Empty;
        TxtFormProveedor.Text = string.Empty;
        TxtGastoDescripcion.Text = string.Empty;
        TxtGastoMonto.Text = string.Empty;
        LblErrorForm.IsVisible = false;

        PkrFormDoc.SelectedIndex = 0;
        PkrFormPago.SelectedIndex = 0;
        SwAfectoIva.IsToggled = true;

        _esGastoForm = false;
        ActualizarModoTipoForm();
        RecalcularTotalesForm();

        PanelDerechoLectura.IsVisible = false;
        PanelGrilla.IsVisible = false;
        PanelFormulario.IsVisible = true;
        BtnNuevaRecepcion.IsEnabled = false;
    }

    private void OnTipoMercaderiaClicked(object? sender, EventArgs e)
    {
        _esGastoForm = false;
        ActualizarModoTipoForm();
        RecalcularTotalesForm();
    }

    private void OnTipoGastoClicked(object? sender, EventArgs e)
    {
        _esGastoForm = true;
        ActualizarModoTipoForm();
        RecalcularTotalesForm();
    }

    private void ActualizarModoTipoForm()
    {
        PanelFormMercaderia.IsVisible = !_esGastoForm;
        PanelFormGasto.IsVisible = _esGastoForm;

        if (_esGastoForm)
        {
            BtnTipoGasto.BackgroundColor = Color.FromArgb("#D97706");
            BtnTipoGasto.TextColor = Colors.White;
            BtnTipoMercaderia.BackgroundColor = Color.FromArgb("#E2E8F0");
            BtnTipoMercaderia.TextColor = Color.FromArgb("#475569");
        }
        else
        {
            BtnTipoMercaderia.BackgroundColor = Color.FromArgb("#2563EB");
            BtnTipoMercaderia.TextColor = Colors.White;
            BtnTipoGasto.BackgroundColor = Color.FromArgb("#E2E8F0");
            BtnTipoGasto.TextColor = Color.FromArgb("#475569");
        }
    }

    private void OnFormDocChanged(object? sender, EventArgs e)
    {
        int idx = PkrFormDoc.SelectedIndex;
        if (idx >= 0 && idx < TiposDocCompra.Length)
            SwAfectoIva.IsToggled = TiposDocCompra[idx].DefaultIva;
    }

    private void OnAfectoIvaToggled(object? sender, ToggledEventArgs e)
    {
        RecalcularTotalesForm();
    }

    private void OnBuscarProdChanged(object? sender, TextChangedEventArgs e)
    {
        string texto = e.NewTextValue?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(texto))
        {
            CvSugerenciasProd.IsVisible = false;
            CvSugerenciasProd.ItemsSource = null;
            return;
        }

        var matches = _catalogoProductos
            .Where(p => BuscadorHelper.CoincidePorInicioDePalabra(texto, p.Nombre, p.CodigoBarra))
            .Take(8)
            .Select(p => new SugerenciaProdCompraVm { Origen = p })
            .ToList();

        CvSugerenciasProd.ItemsSource = matches;
        CvSugerenciasProd.IsVisible = matches.Count > 0;
    }

    private void OnSugerenciaProdSeleccionada(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not SugerenciaProdCompraVm sug)
            return;

        _prodSeleccionado = sug.Origen;
        LblProdSeleccionado.Text = _prodSeleccionado.EsPesable
            ? $"{_prodSeleccionado.Nombre} (en gramos)"
            : $"{_prodSeleccionado.Nombre} (en unidades)";
        TxtItemCosto.Text = _prodSeleccionado.PrecioCosto.ToString("0.##");
        TxtItemCantidad.Text = _prodSeleccionado.EsPesable ? "1000" : "1";

        CvSugerenciasProd.SelectedItem = null;
        CvSugerenciasProd.IsVisible = false;
    }

    private void OnAgregarItemMercaderiaClicked(object? sender, EventArgs e)
    {
        LblErrorForm.IsVisible = false;

        if (_prodSeleccionado is null)
        {
            LblErrorForm.Text = "Selecciona un producto de la lista.";
            LblErrorForm.IsVisible = true;
            return;
        }

        if (!int.TryParse(TxtItemCantidad.Text, out int cant) || cant <= 0)
        {
            LblErrorForm.Text = "Ingresa una cantidad válida mayor a 0.";
            LblErrorForm.IsVisible = true;
            return;
        }

        if (!decimal.TryParse(TxtItemCosto.Text?.Replace(',', '.'), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out decimal costo) || costo <= 0)
        {
            LblErrorForm.Text = "Ingresa un costo neto unitario válido mayor a 0.";
            LblErrorForm.IsVisible = true;
            return;
        }

        int subtotal = (int)Math.Round(cant * costo, MidpointRounding.AwayFromZero);

        _itemsNuevos.Add(new ItemNuevoCompraVm
        {
            ProductoID = _prodSeleccionado.ProductoID,
            Descripcion = _prodSeleccionado.Nombre,
            Cantidad = cant,
            CostoUnitarioNeto = costo,
            SubTotalNeto = subtotal,
            Unidad = _prodSeleccionado.EsPesable ? "gr" : "UN"
        });

        _prodSeleccionado = null;
        LblProdSeleccionado.Text = "Ningún producto seleccionado";
        TxtBuscarProd.Text = string.Empty;
        TxtItemCantidad.Text = string.Empty;
        TxtItemCosto.Text = string.Empty;

        RecalcularTotalesForm();
    }

    private void OnQuitarItemClicked(object? sender, EventArgs e)
    {
        if (sender is Button { BindingContext: ItemNuevoCompraVm item })
        {
            _itemsNuevos.Remove(item);
            RecalcularTotalesForm();
        }
    }

    private void OnGastoMontoChanged(object? sender, TextChangedEventArgs e)
    {
        if (_formateandoMontoGasto)
            return;

        _formateandoMontoGasto = true;
        try
        {
            TxtGastoMonto.Text = MonedaHelper.FormatearEntrada(e.NewTextValue, permitirVacio: true);
            TxtGastoMonto.CursorPosition = TxtGastoMonto.Text?.Length ?? 0;
            RecalcularTotalesForm();
        }
        finally
        {
            _formateandoMontoGasto = false;
        }
    }

    private void RecalcularTotalesForm()
    {
        int neto = _esGastoForm
            ? MonedaHelper.LimpiarEntero(TxtGastoMonto.Text)
            : _itemsNuevos.Sum(i => i.SubTotalNeto);

        int iva = SwAfectoIva.IsToggled
            ? (int)Math.Round(neto * 0.19m, MidpointRounding.AwayFromZero)
            : 0;

        LblFormNeto.Text = MonedaHelper.Formatear(neto, conSigno: true);
        LblFormIva.Text = MonedaHelper.Formatear(iva, conSigno: true);
        LblFormTotal.Text = MonedaHelper.Formatear(neto + iva, conSigno: true);
    }

    private async void OnRutProveedorChanged(object? sender, TextChangedEventArgs e)
    {
        if (_formateandoRut)
            return;

        _formateandoRut = true;
        try
        {
            TxtFormRut.Text = RutHelper.FormatearEnVivo(e.NewTextValue);
            TxtFormRut.CursorPosition = TxtFormRut.Text?.Length ?? 0;
        }
        finally
        {
            _formateandoRut = false;
        }

        string rutActual = TxtFormRut.Text ?? string.Empty;
        if (RutHelper.EsValido(rutActual))
        {
            try
            {
                var services = Application.Current?.Handler?.MauiContext?.Services
                    ?? IPlatformApplication.Current?.Services;
                var scopeFactory = services?.GetService<IServiceScopeFactory>();
                if (scopeFactory is not null)
                {
                    using var scope = scopeFactory.CreateScope();
                    var compraService = scope.ServiceProvider.GetRequiredService<CompraService>();
                    var prov = await compraService.BuscarProveedorPorRutAsync(rutActual);
                    if (prov is not null && string.Equals(TxtFormRut.Text, rutActual, StringComparison.OrdinalIgnoreCase))
                    {
                        TxtFormProveedor.Text = prov.Nombre;
                        PanelSugerenciasProveedor.IsVisible = false;
                    }
                }
            }
            catch
            {
            }
        }
    }

    private async void OnProveedoresGuardadosClicked(object? sender, EventArgs e)
    {
        PanelSugerenciasProveedor.IsVisible = !PanelSugerenciasProveedor.IsVisible;
        if (!PanelSugerenciasProveedor.IsVisible)
            return;

        try
        {
            var services = Application.Current?.Handler?.MauiContext?.Services
                ?? IPlatformApplication.Current?.Services;
            var scopeFactory = services?.GetService<IServiceScopeFactory>();
            if (scopeFactory is null)
                return;

            using var scope = scopeFactory.CreateScope();
            var compraService = scope.ServiceProvider.GetRequiredService<CompraService>();
            var lista = await compraService.ObtenerProveedoresAsync(TxtFormProveedor.Text);
            LstProveedoresGuardados.ItemsSource = lista;
        }
        catch
        {
            LstProveedoresGuardados.ItemsSource = Array.Empty<Proveedor>();
        }
    }

    private void OnProveedorGuardadoSeleccionado(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not Proveedor prov)
            return;

        _formateandoRut = true;
        TxtFormRut.Text = prov.Rut;
        _formateandoRut = false;
        TxtFormProveedor.Text = prov.Nombre;
        LstProveedoresGuardados.SelectedItem = null;
        PanelSugerenciasProveedor.IsVisible = false;
    }

    private async void OnGuardarCompraClicked(object? sender, EventArgs e)
    {
        LblErrorForm.IsVisible = false;

        if (PkrFormDoc.SelectedIndex < 0)
        {
            LblErrorForm.Text = "Debes seleccionar el tipo de documento.";
            LblErrorForm.IsVisible = true;
            return;
        }

        if (!int.TryParse(TxtFormFolio.Text?.Trim(), out int folio) || folio <= 0)
        {
            LblErrorForm.Text = "El N° de Folio es obligatorio y debe ser mayor a 0.";
            LblErrorForm.IsVisible = true;
            return;
        }

        string rutProv = TxtFormRut.Text?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(rutProv))
        {
            LblErrorForm.Text = "El RUT del proveedor es obligatorio.";
            LblErrorForm.IsVisible = true;
            return;
        }

        if (!RutHelper.EsValido(rutProv))
        {
            LblErrorForm.Text = "El RUT del proveedor no es válido.";
            LblErrorForm.IsVisible = true;
            return;
        }

        string nombreProv = TxtFormProveedor.Text?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(nombreProv))
        {
            LblErrorForm.Text = "El nombre del proveedor o comercio es obligatorio.";
            LblErrorForm.IsVisible = true;
            return;
        }

        if (PkrFormPago.SelectedIndex < 0)
        {
            LblErrorForm.Text = "Debes seleccionar una forma de pago.";
            LblErrorForm.IsVisible = true;
            return;
        }

        int idxDoc = PkrFormDoc.SelectedIndex;
        var docInfo = TiposDocCompra[idxDoc];

        var compra = new Compra
        {
            TipoCompra = _esGastoForm ? "Gasto" : "Mercaderia",
            CategoriaGasto = _esGastoForm ? (PkrCategoriaGasto.SelectedItem as string ?? "Otros Gastos") : null,
            TipoDocumento = docInfo.Codigo,
            Documento = docInfo.Etiqueta.Split(" - ")[1],
            FolioDocumento = folio,
            ProveedorRut = TxtFormRut.Text?.Trim() ?? string.Empty,
            ProveedorNombre = TxtFormProveedor.Text?.Trim() ?? string.Empty,
            FormaPago = PkrFormPago.SelectedItem as string ?? "Contado",
            UsuarioOperador = _usuarioActual?.NombreUsuario ?? "Sistema"
        };

        List<CompraDetalle> detalles;
        if (_esGastoForm)
        {
            int montoGasto = MonedaHelper.LimpiarEntero(TxtGastoMonto.Text);
            string desc = TxtGastoDescripcion.Text?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(desc))
            {
                LblErrorForm.Text = "Ingresa una descripción para el gasto.";
                LblErrorForm.IsVisible = true;
                return;
            }

            detalles =
            [
                new CompraDetalle
                {
                    ProductoID = null,
                    Descripcion = desc,
                    Cantidad = 1,
                    CostoUnitarioNeto = montoGasto,
                    SubTotalNeto = montoGasto,
                    Unidad = "UN"
                }
            ];
        }
        else
        {
            detalles = _itemsNuevos.Select(i => new CompraDetalle
            {
                ProductoID = i.ProductoID,
                Descripcion = i.Descripcion,
                Cantidad = i.Cantidad,
                CostoUnitarioNeto = i.CostoUnitarioNeto,
                SubTotalNeto = i.SubTotalNeto,
                Unidad = i.Unidad
            }).ToList();
        }

        try
        {
            var services = Application.Current?.Handler?.MauiContext?.Services
                ?? IPlatformApplication.Current?.Services;
            var scopeFactory = services?.GetService<IServiceScopeFactory>();
            if (scopeFactory is null)
                return;

            using var scope = scopeFactory.CreateScope();
            var compraService = scope.ServiceProvider.GetRequiredService<CompraService>();
            var guardada = await compraService.RegistrarCompraAsync(
                compra,
                detalles,
                SwActualizarCosto.IsToggled,
                SwAfectoIva.IsToggled);

            MostrarModoLectura(null);
            await CargarDatosAsync();

            var sel = _comprasVisibles.FirstOrDefault(x => x.CompraID == guardada.CompraID);
            if (sel is not null)
            {
                CvCompras.SelectedItem = sel;
                await CargarDetalleLecturaAsync(sel);
            }
        }
        catch (Exception ex)
        {
            LblErrorForm.Text = ex.Message;
            LblErrorForm.IsVisible = true;
        }
    }

    private void OnCancelarFormClicked(object? sender, EventArgs e)
    {
        MostrarModoLectura(_compraSeleccionada);
    }

    private void OnEditarEncabezadoClicked(object? sender, EventArgs e)
    {
        if (_compraSeleccionada is null)
            return;

        var c = _compraSeleccionada.Origen;
        TxtEditFolio.Text = c.FolioDocumento > 0 ? c.FolioDocumento.ToString() : string.Empty;
        _formateandoRut = true;
        TxtEditRut.Text = c.ProveedorRut;
        _formateandoRut = false;
        TxtEditProveedor.Text = c.ProveedorNombre;
        int idxPago = ((List<string>)PkrEditPago.ItemsSource).FindIndex(x => string.Equals(x, c.FormaPago, StringComparison.OrdinalIgnoreCase));
        PkrEditPago.SelectedIndex = idxPago >= 0 ? idxPago : 0;

        PanelLectura.IsVisible = false;
        PanelEditarEncabezado.IsVisible = true;
    }

    private void OnEditRutChanged(object? sender, TextChangedEventArgs e)
    {
        if (_formateandoRut)
            return;

        _formateandoRut = true;
        try
        {
            TxtEditRut.Text = RutHelper.FormatearEnVivo(e.NewTextValue);
            TxtEditRut.CursorPosition = TxtEditRut.Text?.Length ?? 0;
        }
        finally
        {
            _formateandoRut = false;
        }
    }

    private void OnCancelarEncabezadoClicked(object? sender, EventArgs e)
    {
        PanelEditarEncabezado.IsVisible = false;
        PanelLectura.IsVisible = true;
    }

    private async void OnGuardarEncabezadoClicked(object? sender, EventArgs e)
    {
        if (_compraSeleccionada is null)
            return;

        var pagina = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
        if (!int.TryParse(TxtEditFolio.Text?.Trim(), out int folio) || folio <= 0)
        {
            await pagina.DisplayAlertAsync("Editar Recepción", "El N° de Folio debe ser mayor a 0.", "Aceptar");
            return;
        }

        try
        {
            var services = Application.Current?.Handler?.MauiContext?.Services
                ?? IPlatformApplication.Current?.Services;
            var scopeFactory = services?.GetService<IServiceScopeFactory>();
            if (scopeFactory is null)
                return;

            using var scope = scopeFactory.CreateScope();
            var compraService = scope.ServiceProvider.GetRequiredService<CompraService>();
            await compraService.ActualizarEncabezadoCompraAsync(
                _compraSeleccionada.CompraID,
                folio,
                TxtEditRut.Text ?? string.Empty,
                TxtEditProveedor.Text ?? string.Empty,
                PkrEditPago.SelectedItem as string ?? "Contado");

            PanelEditarEncabezado.IsVisible = false;
            PanelLectura.IsVisible = true;
            await CargarDatosAsync();
            await pagina.DisplayAlertAsync("Recepción Actualizada", "Datos de la recepción actualizados correctamente.", "Aceptar");
        }
        catch (Exception ex)
        {
            await pagina.DisplayAlertAsync("Editar Recepción", ex.Message, "Aceptar");
        }
    }

    private async void OnAnularCompraClicked(object? sender, EventArgs e)
    {
        if (_compraSeleccionada is null)
            return;

        var pagina = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
        string msgExtra = _compraSeleccionada.EsGasto
            ? string.Empty
            : " Se descontará del stock la mercadería ingresada.";

        bool confirmar = await pagina.DisplayAlertAsync(
            "Anular Recepción",
            $"¿Deseas anular esta recepción de {_compraSeleccionada.ProveedorNombre}?{msgExtra}",
            "Sí, anular",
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
            var compraService = scope.ServiceProvider.GetRequiredService<CompraService>();
            await compraService.AnularCompraAsync(_compraSeleccionada.CompraID);
            await CargarDatosAsync();
        }
        catch (Exception ex)
        {
            await pagina.DisplayAlertAsync("Recepción de Compras", ex.Message, "Aceptar");
        }
    }

    private async void OnCompraSeleccionadaChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (PanelFormulario.IsVisible)
            return;

        if (e.CurrentSelection.FirstOrDefault() is CompraFilaVm fila)
            await CargarDetalleLecturaAsync(fila);
        else
            MostrarModoLectura(null);
    }

    private async void OnFiltroTextoChanged(object? sender, TextChangedEventArgs e)
    {
        if (!_inicializando)
            await CargarDatosAsync();
    }

    private async void OnFiltroSelectChanged(object? sender, EventArgs e)
    {
        if (!_inicializando)
            await CargarDatosAsync();
    }

    private async void OnFechaChanged(object? sender, DateChangedEventArgs e)
    {
        if (!_inicializando)
            await CargarDatosAsync();
    }

    private async void OnFiltroHoyClicked(object? sender, EventArgs e)
    {
        await AplicarRangoFechasAsync(DateTime.Today, DateTime.Today);
    }

    private async void OnFiltroAyerClicked(object? sender, EventArgs e)
    {
        var ayer = DateTime.Today.AddDays(-1);
        await AplicarRangoFechasAsync(ayer, ayer);
    }

    private async void OnFiltroSemanaClicked(object? sender, EventArgs e)
    {
        await AplicarRangoFechasAsync(DateTime.Today.AddDays(-6), DateTime.Today);
    }

    private async void OnFiltroMesClicked(object? sender, EventArgs e)
    {
        var inicioMes = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        await AplicarRangoFechasAsync(inicioMes, DateTime.Today);
    }

    private async void OnFiltroMesAnteriorClicked(object? sender, EventArgs e)
    {
        var inicioMesActual = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        await AplicarRangoFechasAsync(inicioMesActual.AddMonths(-1), inicioMesActual.AddDays(-1));
    }

    private async void OnFiltroAnioClicked(object? sender, EventArgs e)
    {
        await AplicarRangoFechasAsync(new DateTime(DateTime.Today.Year, 1, 1), DateTime.Today);
    }

    private async Task AplicarRangoFechasAsync(DateTime desde, DateTime hasta)
    {
        _inicializando = true;
        DpDesde.Date = desde;
        DpHasta.Date = hasta;
        _inicializando = false;
        await CargarDatosAsync();
    }

    private async void OnRecargarClicked(object? sender, EventArgs e)
    {
        await CargarDatosAsync();
    }
}
