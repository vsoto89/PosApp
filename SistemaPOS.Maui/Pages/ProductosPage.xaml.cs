using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using SistemaPOS.Core.Helpers;
using SistemaPOS.Core.Models;
using SistemaPOS.Core.Services;
using SistemaPOS.Maui.Helpers;
using SistemaPOS.Maui.Modals;

namespace SistemaPOS.Maui.Pages;

public sealed class ProductoFilaVm
{
    public required Producto Origen { get; init; }
    public int ProductoID => Origen.ProductoID;
    public string Nombre => Origen.Nombre;
    public string SubtituloInfo => string.IsNullOrWhiteSpace(Origen.Marca)
        ? $"{Origen.CodigoBarra}  •  {Origen.Categoria} / {Origen.Familia}"
        : $"{Origen.CodigoBarra}  •  {Origen.Marca}  •  {Origen.Categoria} / {Origen.Familia}";
    public string? RutaImagen => ImagenProductoHelper.ResolverRutaLocal(Origen.ImagenArchivo);
    public bool TieneImagen => RutaImagen is not null;
    public ImageSource? ImagenThumbnail => ImagenProductoHelper.CrearImageSource(Origen.ImagenArchivo, maxDimensionPx: 76);

    public string TextoStock => !Origen.ControlarStock
        ? "Sin control"
        : (Origen.EsPesable
            ? (Origen.Stock >= 1000 ? $"{(Origen.Stock / 1000.0):0.0} Kg" : $"{Origen.Stock} g")
            : $"{Origen.Stock} un.");

    public Color ColorStock => !Origen.ControlarStock || Origen.Stock > Origen.StockMinimo
        ? Color.FromArgb("#10B981")
        : (Origen.Stock > 0 ? Color.FromArgb("#F59E0B") : Color.FromArgb("#EF4444"));

    public string CostoFormateado
    {
        get
        {
            decimal visible = Origen.EsPesable ? Origen.PrecioCosto * 1000m : Origen.PrecioCosto;
            string sufijo = Origen.EsPesable ? "/Kg" : string.Empty;
            return $"{MonedaHelper.Formatear(visible, conSigno: true)}{sufijo}";
        }
    }

    public string VentaFormateada
    {
        get
        {
            decimal visible = Origen.EsPesable ? Origen.PrecioVenta * 1000m : Origen.PrecioVenta;
            string sufijo = Origen.EsPesable ? "/Kg" : string.Empty;
            return $"{MonedaHelper.Formatear(visible, conSigno: true)}{sufijo}";
        }
    }

    public string MargenFormateado => $"{Origen.PorcentajeMargen:0.0}%";

    public Color ColorMargen => Origen.PorcentajeMargen >= 0m
        ? Color.FromArgb("#059669")
        : Color.FromArgb("#DC2626");
}

public partial class ProductosPage : ContentPage
{
    private const decimal FactorIva = 1.19m;
    private const int TamanoPagina = 100;

    private readonly Usuario? _usuarioActual;
    private List<Producto> _productosCache = [];
    private ProductoFilaVm? _seleccionado;
    private string? _imagenArchivoPendiente;
    private bool _quitarImagenPendiente;
    private int _limiteActual = TamanoPagina;

    private ConfiguracionPos _configActual = new();
    private List<string> _nombresListas = ListaPrecioHelper.ObtenerNombresListas(null);
    private readonly Dictionary<int, (Entry Nombre, Entry Precio, Entry CantMin)> _inputsListas = new();
    private readonly List<int> _listasVisiblesProducto = [];

    private bool _modoEdicion;
    private bool _modoCreacion;
    private bool _enModoFormulario => _modoEdicion || _modoCreacion;
    private bool _actualizandoPrecios;

    public ProductosPage(Usuario? usuario = null)
    {
        _usuarioActual = usuario;
        InitializeComponent();

        ConfigurarModoFormulario(activar: false, esCreacion: false);
        MostrarDetalle(null);
    }

    public async Task CargarDatosAsync()
    {
        try
        {
            var services = Application.Current?.Handler?.MauiContext?.Services
                ?? IPlatformApplication.Current?.Services;
            if (services is null)
            {
                MostrarErrorForm("No se pudo resolver los servicios desde el contenedor.");
                return;
            }

            using var scope = services.CreateScope();
            var productoService = scope.ServiceProvider.GetRequiredService<ProductoService>();
            var cfgService = scope.ServiceProvider.GetRequiredService<ConfiguracionService>();

            _configActual = await cfgService.ObtenerConfiguracionAsync();
            _nombresListas = ListaPrecioHelper.ObtenerNombresListas(_configActual);

            _productosCache = await productoService.ObtenerProductosActivosAsync();
            ActualizarFiltroCategorias();
            AplicarFiltrosYRenderizar();
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Error al cargar productos", ex.Message, "Aceptar");
        }
    }

    private ProductoService? ObtenerProductoService()
    {
        var services = Application.Current?.Handler?.MauiContext?.Services
            ?? IPlatformApplication.Current?.Services;

        return services?.GetService<ProductoService>();
    }

    private void ActualizarFiltroCategorias()
    {
        string? seleccionPrevia = PkrCategoriaFiltro.SelectedItem as string;

        var categorias = new List<string> { "Todas" };
        categorias.AddRange(_productosCache
            .Select(p => p.Categoria)
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Distinct()
            .OrderBy(c => c));

        PkrCategoriaFiltro.SelectedIndexChanged -= OnFiltroChanged;
        PkrCategoriaFiltro.ItemsSource = categorias;

        int idx = !string.IsNullOrWhiteSpace(seleccionPrevia)
            ? categorias.IndexOf(seleccionPrevia)
            : 0;

        PkrCategoriaFiltro.SelectedIndex = idx >= 0 ? idx : 0;
        PkrCategoriaFiltro.SelectedIndexChanged += OnFiltroChanged;
    }

    private void AplicarFiltrosYRenderizar()
    {
        string texto = (TxtBuscarProducto.Text ?? string.Empty).Trim();
        string categoriaSeleccionada = PkrCategoriaFiltro.SelectedItem as string ?? "Todas";

        var query = _productosCache.AsEnumerable();

        if (!string.Equals(categoriaSeleccionada, "Todas", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(p => string.Equals(p.Categoria, categoriaSeleccionada, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(texto))
        {
            query = query.Where(p =>
                BuscadorHelper.CoincidePorInicioDePalabra(texto, p.Nombre, p.CodigoBarra, p.CodigoInterno, p.Marca));
        }

        var totalCoincidencias = query.ToList();
        bool hayMas = totalCoincidencias.Count > _limiteActual;

        var filtrados = totalCoincidencias
            .Take(_limiteActual)
            .Select(p => new ProductoFilaVm { Origen = p })
            .ToList();

        LblResumenCatalogo.Text = $"{totalCoincidencias.Count} de {_productosCache.Count} producto(s) activo(s)";
        LblContadorCatalogo.Text = $"Mostrando {filtrados.Count} de {totalCoincidencias.Count} producto(s)";
        BtnCargarMas.IsVisible = hayMas;

        CvProductos.ItemsSource = filtrados;

        if (_seleccionado is not null)
        {
            var actualizado = filtrados.FirstOrDefault(x => x.ProductoID == _seleccionado.ProductoID);
            _seleccionado = actualizado;
            CvProductos.SelectedItem = actualizado;
            if (!_enModoFormulario)
                MostrarDetalle(actualizado);
        }
        else if (!_enModoFormulario)
        {
            MostrarDetalle(null);
        }
    }

    private void OnProductoSeleccionadoChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_enModoFormulario)
        {
            CvProductos.SelectedItem = _seleccionado;
            return;
        }

        _seleccionado = e.CurrentSelection.FirstOrDefault() as ProductoFilaVm;
        MostrarDetalle(_seleccionado);
    }

    private void MostrarDetalle(ProductoFilaVm? vm)
    {
        LblErrorForm.IsVisible = false;
        _imagenArchivoPendiente = null;
        _quitarImagenPendiente = false;

        if (vm is null)
        {
            LblLecSubtitulo.Text = "Selecciona un producto para ver o editar";
            LblLecSinSeleccion.IsVisible = true;
            PanelLecContenido.IsVisible = false;
            ImgLecPreview.Source = null;
            ImgLecPreview.IsVisible = false;
            BtnEditar.IsEnabled = false;
            BtnEditar.Opacity = 0.45;
            BtnEliminar.IsEnabled = false;
            BtnEliminar.Opacity = 0.45;
            return;
        }

        var prod = vm.Origen;
        LblLecSinSeleccion.IsVisible = false;
        PanelLecContenido.IsVisible = true;
        LblLecSubtitulo.Text = string.IsNullOrWhiteSpace(prod.CodigoInterno)
            ? $"ID #{prod.ProductoID} · Cód: {prod.CodigoBarra}"
            : $"ID #{prod.ProductoID} · Cód: {prod.CodigoBarra} · SKU: {prod.CodigoInterno}";

        LblLecNombre.Text = string.IsNullOrWhiteSpace(prod.NombreCorto)
            ? prod.Nombre
            : $"{prod.Nombre} (POS: {prod.NombreCorto})";
        var todasCats = prod.ObtenerCategoriasTodas();
        string catsTexto = todasCats.Count > 1
            ? $"{prod.Categoria} (+{string.Join(", ", todasCats.Skip(1))})"
            : prod.Categoria;
        var todasFams = prod.ObtenerFamiliasTodas();
        string famsTexto = string.Join(", ", todasFams);
        LblLecClasificacion.Text = string.IsNullOrWhiteSpace(prod.Marca)
            ? $"{catsTexto} / {famsTexto}"
            : $"Marca: {prod.Marca} · {catsTexto} / {famsTexto}";

        LblLecStock.Text = prod.ControlarStock
            ? $"Stock: {vm.TextoStock} (Mín: {(prod.StockMinimo > 0 ? prod.StockMinimo.ToString() : "Global")})"
            : "Stock: Sin control de inventario";

        if (prod.FechaVencimiento.HasValue)
        {
            LblLecVencimiento.Text = $"Vence: {prod.FechaVencimiento.Value:dd/MM/yyyy}";
            LblLecVencimiento.IsVisible = true;
        }
        else
        {
            LblLecVencimiento.IsVisible = false;
        }

        LblLecPreciosBase.Text = $"Costo Neto: {vm.CostoFormateado}  |  Venta (Lista 1): {vm.VentaFormateada}";
        LblLecMargen.Text = $"Margen: {prod.PorcentajeMargen:0.0}% (Ganancia Neta: {MonedaHelper.Formatear(Math.Round(prod.EsPesable ? prod.GananciaNeta * 1000m : prod.GananciaNeta, 0), conSigno: true)})";

        if (prod.OfertaActiva && prod.PrecioOferta > 0m)
        {
            decimal ofertaVis = prod.EsPesable ? prod.PrecioOferta * 1000m : prod.PrecioOferta;
            LblLecOferta.Text = $"Oferta Activa: {MonedaHelper.Formatear(ofertaVis, conSigno: true)}{(prod.EsPesable ? "/Kg" : string.Empty)}";
            LblLecOferta.IsVisible = true;
        }
        else
        {
            LblLecOferta.IsVisible = false;
        }

        ContenedorLecListas.Children.Clear();
        var listas = ListaPrecioHelper.DeserializarListas(prod.ListasPreciosJson);
        int maxVis = Math.Clamp(_configActual.CantidadListasPrecios, 1, ListaPrecioHelper.MaxListas);
        foreach (var l in listas.Where(x => x.Numero >= 2 && x.Numero <= maxVis && x.Precio > 0m))
        {
            string nombreL = l.Numero <= _nombresListas.Count ? _nombresListas[l.Numero - 1] : $"Lista {l.Numero}";
            decimal pVis = prod.EsPesable ? l.Precio * 1000m : l.Precio;
            string cantTxt = l.CantidadMinima > 0 ? $" (desde {l.CantidadMinima} un.)" : " (por cliente)";
            ContenedorLecListas.Children.Add(new Label
            {
                Text = $"• {nombreL}: {MonedaHelper.Formatear(pVis, conSigno: true)}{cantTxt}",
                FontSize = 11.5,
                TextColor = Color.FromArgb("#0284C7")
            });
        }

        var imgSrc = ImagenProductoHelper.CrearImageSource(prod.ImagenArchivo, maxDimensionPx: 140);
        ImgLecPreview.Source = imgSrc;
        ImgLecPreview.IsVisible = imgSrc is not null;

        BtnEditar.IsEnabled = true;
        BtnEditar.Opacity = 1;
        BtnEliminar.IsEnabled = true;
        BtnEliminar.Opacity = 1;
    }

    private void ActualizarPreviewImagen(string? nombreArchivo)
    {
        string? ruta = ImagenProductoHelper.ResolverRutaLocal(nombreArchivo);
        if (ruta is null)
        {
            Dispatcher.Dispatch(() =>
            {
                ImgPreviewProducto.Source = null;
                ImgPreviewProducto.IsVisible = false;
                LblNombreArchivoImagen.Text = "Sin imagen asignada";
                BtnQuitarImagen.IsEnabled = false;
            });
            return;
        }

        ImageSource? previewSource = ImagenProductoHelper.CrearImageSource(nombreArchivo, maxDimensionPx: 128);
        string nombre = Path.GetFileName(ruta);

        Dispatcher.Dispatch(() =>
        {
            ImgPreviewProducto.Source = null;
            ImgPreviewProducto.IsVisible = true;
            ImgPreviewProducto.Source = previewSource;
            LblNombreArchivoImagen.Text = nombre;
            BtnQuitarImagen.IsEnabled = _enModoFormulario;
        });
    }

    private void RenderizarFilasListasPrecios(List<PrecioListaItem>? valores = null)
    {
        bool oscuro = Application.Current?.RequestedTheme == AppTheme.Dark;
        ContenedorListasPrecios.Children.Clear();
        _inputsListas.Clear();

        BtnAgregarLista.IsEnabled = _listasVisiblesProducto.Count < ListaPrecioHelper.MaxListas - 1;

        if (_listasVisiblesProducto.Count == 0)
        {
            ContenedorListasPrecios.Children.Add(new Label
            {
                Text = "Solo Lista 1 (Público) activa. Presiona '+ Agregar lista' si este producto usa más listas (hasta 10).",
                FontSize = 11.5,
                TextColor = Color.FromArgb(oscuro ? "#94A3B8" : "#64748B")
            });
            return;
        }

        bool esPesable = SwEsPesable.IsToggled;

        foreach (int num in _listasVisiblesProducto.OrderBy(n => n))
        {
            string nombreDef = num <= _nombresListas.Count ? _nombresListas[num - 1] : $"Lista {num}";
            var existente = valores?.FirstOrDefault(x => x.Numero == num);
            decimal precioVal = existente is not null
                ? (esPesable ? existente.Precio * 1000m : existente.Precio)
                : 0m;
            int cantMinVal = existente?.CantidadMinima ?? 0;

            var row = new Grid
            {
                ColumnDefinitions =
                [
                    new ColumnDefinition(new GridLength(1.1, GridUnitType.Star)),
                    new ColumnDefinition(new GridLength(1.0, GridUnitType.Star)),
                    new ColumnDefinition(new GridLength(0.85, GridUnitType.Star)),
                    new ColumnDefinition(new GridLength(38, GridUnitType.Absolute))
                ],
                ColumnSpacing = 8
            };

            var txtNom = new Entry
            {
                Text = nombreDef,
                Placeholder = $"Lista {num}",
                FontSize = 12,
                BackgroundColor = Color.FromArgb(oscuro ? "#0F172A" : "#FFFFFF"),
                TextColor = Color.FromArgb(oscuro ? "#F1F5F9" : "#0F172A")
            };

            var txtPrecio = new Entry
            {
                Text = precioVal > 0m ? MonedaHelper.Formatear(Math.Round(precioVal, 0), conSigno: false) : string.Empty,
                Placeholder = "0",
                Keyboard = Keyboard.Numeric,
                FontSize = 12.5,
                FontAttributes = FontAttributes.Bold,
                BackgroundColor = Color.FromArgb(oscuro ? "#0F172A" : "#FFFFFF"),
                TextColor = Color.FromArgb("#0284C7")
            };
            txtPrecio.TextChanged += OnEnteroFormateadoChanged;

            var txtCantMin = new Entry
            {
                Text = cantMinVal > 0 ? MonedaHelper.Formatear(cantMinVal, conSigno: false) : "0",
                Placeholder = "0",
                Keyboard = Keyboard.Numeric,
                FontSize = 12,
                BackgroundColor = Color.FromArgb(oscuro ? "#0F172A" : "#FFFFFF"),
                TextColor = Color.FromArgb(oscuro ? "#F1F5F9" : "#0F172A")
            };
            txtCantMin.TextChanged += OnEnteroFormateadoChanged;

            var btnQuitar = new Button
            {
                Text = IconosPos.Cancelar,
                FontFamily = "MaterialIcons",
                MinimumWidthRequest = 38,
                WidthRequest = 38,
                HeightRequest = 36,
                Padding = new Thickness(0),
                CornerRadius = 8,
                FontSize = 15,
                BackgroundColor = Color.FromArgb(oscuro ? "#450A0A" : "#FEE2E2"),
                TextColor = Color.FromArgb(oscuro ? "#FCA5A5" : "#DC2626"),
                HorizontalOptions = LayoutOptions.Center,
                VerticalOptions = LayoutOptions.Center
            };
            int numCaptura = num;
            btnQuitar.Clicked += (_, _) =>
            {
                var actuales = LeerListasDesdeFormulario(SwEsPesable.IsToggled);
                _listasVisiblesProducto.Remove(numCaptura);
                RenderizarFilasListasPrecios(actuales);
            };

            row.Add(txtNom, 0, 0);
            row.Add(txtPrecio, 1, 0);
            row.Add(txtCantMin, 2, 0);
            row.Add(btnQuitar, 3, 0);

            _inputsListas[num] = (txtNom, txtPrecio, txtCantMin);
            ContenedorListasPrecios.Children.Add(row);
        }
    }

    private List<PrecioListaItem> LeerListasDesdeFormulario(bool esPesable)
    {
        var resultado = new List<PrecioListaItem>();
        foreach (var kv in _inputsListas.OrderBy(k => k.Key))
        {
            int num = kv.Key;
            string nom = (kv.Value.Nombre.Text ?? string.Empty).Trim();
            if (!string.IsNullOrWhiteSpace(nom) && num - 1 < _nombresListas.Count)
                _nombresListas[num - 1] = nom;

            decimal precioVis = LeerDecimal(kv.Value.Precio.Text);
            decimal precioBase = esPesable ? precioVis / 1000m : precioVis;
            int cantMin = MonedaHelper.LimpiarEntero(kv.Value.CantMin.Text);

            if (precioBase > 0m || cantMin > 0)
            {
                resultado.Add(new PrecioListaItem
                {
                    Numero = num,
                    Precio = Math.Max(0m, precioBase),
                    CantidadMinima = Math.Max(0, cantMin)
                });
            }
        }
        return resultado;
    }

    private void ConfigurarModoFormulario(bool activar, bool esCreacion)
    {
        _modoEdicion = activar && !esCreacion;
        _modoCreacion = activar && esCreacion;

        BarraSuperiorCatalogo.IsVisible = !activar;
        PanelCatalogo.IsVisible = !activar;
        PanelDetalleLectura.IsVisible = !activar;
        PanelFormularioCompleto.IsVisible = activar;

        if (!activar)
            return;

        LblTituloFormulario.Text = _modoCreacion
            ? "Registrar Nuevo Producto"
            : _seleccionado is not null
                ? $"Editar Producto #{_seleccionado.ProductoID}"
                : "Editar Producto";

        LblSubtituloFormulario.Text = _modoCreacion
            ? "Completa la ficha del producto, precio directo, oferta y listas de precios"
            : "Modifica los datos del producto y guarda los cambios";
    }

    private void OnNuevoProductoClicked(object? sender, EventArgs e)
    {
        if (_enModoFormulario)
            return;

        CvProductos.SelectedItem = null;
        _seleccionado = null;
        _imagenArchivoPendiente = null;
        _quitarImagenPendiente = false;

        _actualizandoPrecios = true;
        TxtCodigoBarra.Text = string.Empty;
        TxtCodigoInterno.Text = string.Empty;
        TxtNombre.Text = string.Empty;
        TxtNombreCorto.Text = string.Empty;
        TxtMarca.Text = string.Empty;
        TxtCategoria.Text = "General";
        TxtFamilia.Text = "General";
        SwEsPesable.IsToggled = false;
        SwControlarStock.IsToggled = true;
        ActualizarEtiquetasPesable(false);
        TxtPrecioCosto.Text = "0";
        TxtMargenPorcentaje.Text = "0";
        TxtPrecioVenta.Text = "0";
        SwOfertaActiva.IsToggled = false;
        TxtPrecioOferta.Text = string.Empty;
        TxtPrecioOferta.IsEnabled = false;
        TxtStock.Text = "0";
        TxtStockMinimo.Text = "0";
        SwTieneVencimiento.IsToggled = false;
        DpFechaVencimiento.IsEnabled = false;
        DpFechaVencimiento.Date = DateTime.Today.AddMonths(1);
        _actualizandoPrecios = false;

        RecalcularGananciaPreview();
        ActualizarPreviewImagen(null);

        _listasVisiblesProducto.Clear();
        RenderizarFilasListasPrecios(null);

        ConfigurarModoFormulario(activar: true, esCreacion: true);
        TxtCodigoBarra.Focus();
    }

    private void OnEditarClicked(object? sender, EventArgs e)
    {
        if (_seleccionado is null || _enModoFormulario)
            return;

        var prod = _seleccionado.Origen;
        _imagenArchivoPendiente = null;
        _quitarImagenPendiente = false;

        _actualizandoPrecios = true;
        TxtCodigoBarra.Text = prod.CodigoBarra;
        TxtCodigoInterno.Text = prod.CodigoInterno;
        TxtNombre.Text = prod.Nombre;
        TxtNombreCorto.Text = prod.NombreCorto;
        TxtMarca.Text = prod.Marca;
        var todasCatsProd = prod.ObtenerCategoriasTodas();
        var todasFamsProd = prod.ObtenerFamiliasTodas();
        TxtCategoria.Text = todasCatsProd.Count > 0 ? string.Join(", ", todasCatsProd) : "General";
        TxtFamilia.Text = todasFamsProd.Count > 0 ? string.Join(", ", todasFamsProd) : "General";
        SwEsPesable.IsToggled = prod.EsPesable;
        SwControlarStock.IsToggled = prod.ControlarStock;
        ActualizarEtiquetasPesable(prod.EsPesable);

        decimal costoInput = prod.EsPesable ? prod.PrecioCosto * 1000m : prod.PrecioCosto;
        decimal ventaInput = prod.EsPesable ? prod.PrecioVenta * 1000m : prod.PrecioVenta;
        decimal ofertaInput = prod.EsPesable ? prod.PrecioOferta * 1000m : prod.PrecioOferta;

        TxtPrecioCosto.Text = costoInput > 0m ? MonedaHelper.Formatear(Math.Round(costoInput, 0), conSigno: false) : "0";
        TxtPrecioVenta.Text = ventaInput > 0m ? MonedaHelper.Formatear(Math.Round(ventaInput, 0), conSigno: false) : "0";
        TxtMargenPorcentaje.Text = prod.PorcentajeMargen.ToString("0.#", CultureInfo.CurrentCulture);

        SwOfertaActiva.IsToggled = prod.OfertaActiva;
        TxtPrecioOferta.IsEnabled = prod.OfertaActiva;
        TxtPrecioOferta.Text = ofertaInput > 0m ? MonedaHelper.Formatear(Math.Round(ofertaInput, 0), conSigno: false) : string.Empty;

        TxtStock.Text = MonedaHelper.Formatear(prod.Stock, conSigno: false);
        TxtStockMinimo.Text = MonedaHelper.Formatear(prod.StockMinimo, conSigno: false);
        SwTieneVencimiento.IsToggled = prod.FechaVencimiento.HasValue;
        DpFechaVencimiento.IsEnabled = prod.FechaVencimiento.HasValue;
        DpFechaVencimiento.Date = prod.FechaVencimiento ?? DateTime.Today.AddMonths(1);
        _actualizandoPrecios = false;

        RecalcularGananciaPreview();
        ActualizarPreviewImagen(prod.ImagenArchivo);

        var listas = ListaPrecioHelper.DeserializarListas(prod.ListasPreciosJson);
        _listasVisiblesProducto.Clear();
        foreach (var l in listas.Where(x => x.Numero is >= 2 and <= ListaPrecioHelper.MaxListas && (x.Precio > 0m || x.CantidadMinima > 0)))
        {
            if (!_listasVisiblesProducto.Contains(l.Numero))
                _listasVisiblesProducto.Add(l.Numero);
        }
        RenderizarFilasListasPrecios(listas);

        ConfigurarModoFormulario(activar: true, esCreacion: false);
        TxtNombre.Focus();
    }

    private void OnCancelarFormularioClicked(object? sender, EventArgs e)
    {
        _imagenArchivoPendiente = null;
        _quitarImagenPendiente = false;
        ConfigurarModoFormulario(activar: false, esCreacion: false);
        MostrarDetalle(_seleccionado);
    }

    private async void OnGuardarProductoClicked(object? sender, EventArgs e)
    {
        if (!_enModoFormulario)
            return;

        LblErrorForm.IsVisible = false;

        try
        {
            var services = Application.Current?.Handler?.MauiContext?.Services
                ?? IPlatformApplication.Current?.Services;
            if (services is null)
            {
                MostrarErrorForm("No se encontraron los servicios.");
                return;
            }

            using var scope = services.CreateScope();
            var productoService = scope.ServiceProvider.GetRequiredService<ProductoService>();
            var cfgService = scope.ServiceProvider.GetRequiredService<ConfiguracionService>();

            bool esPesable = SwEsPesable.IsToggled;
            decimal costoIngresado = LeerDecimal(TxtPrecioCosto.Text);
            decimal ventaIngresada = LeerDecimal(TxtPrecioVenta.Text);
            decimal ofertaIngresada = SwOfertaActiva.IsToggled ? LeerDecimal(TxtPrecioOferta.Text) : 0m;

            int stock = MonedaHelper.LimpiarEntero(TxtStock.Text);
            int stockMin = MonedaHelper.LimpiarEntero(TxtStockMinimo.Text);

            var listas = LeerListasDesdeFormulario(esPesable);
            int maxListaUsada = listas.Count > 0 ? listas.Max(l => l.Numero) : 1;

            string? imagenFinal = _quitarImagenPendiente
                ? null
                : _imagenArchivoPendiente ?? (_modoCreacion ? null : _seleccionado!.Origen.ImagenArchivo);

            var todasCatsInput = (TxtCategoria.Text ?? string.Empty)
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(c => !string.IsNullOrWhiteSpace(c))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            string catPrimaria = todasCatsInput.Count > 0 ? todasCatsInput[0] : "General";
            var listaExtras = todasCatsInput.Skip(1).ToList();

            var todasFamsInput = (TxtFamilia.Text ?? string.Empty)
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(f => !string.IsNullOrWhiteSpace(f))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            string famPrimaria = todasFamsInput.Count > 0 ? todasFamsInput[0] : "General";

            var producto = new Producto
            {
                ProductoID = _modoCreacion ? 0 : _seleccionado!.ProductoID,
                CodigoBarra = TxtCodigoBarra.Text ?? string.Empty,
                CodigoInterno = TxtCodigoInterno.Text ?? string.Empty,
                Nombre = TxtNombre.Text ?? string.Empty,
                NombreCorto = TxtNombreCorto.Text ?? string.Empty,
                Marca = TxtMarca.Text ?? string.Empty,
                Categoria = catPrimaria,
                CategoriasExtraJson = System.Text.Json.JsonSerializer.Serialize(listaExtras),
                FamiliasPorCategoriaJson = _modoCreacion ? "{}" : _seleccionado!.Origen.FamiliasPorCategoriaJson,
                Familia = famPrimaria,
                EsPesable = esPesable,
                ControlarStock = SwControlarStock.IsToggled,
                PrecioCosto = esPesable ? costoIngresado / 1000m : costoIngresado,
                PrecioVenta = esPesable ? ventaIngresada / 1000m : ventaIngresada,
                OfertaActiva = SwOfertaActiva.IsToggled,
                PrecioOferta = esPesable ? ofertaIngresada / 1000m : ofertaIngresada,
                ListasPreciosJson = ListaPrecioHelper.SerializarListas(listas),
                Stock = stock,
                StockMinimo = stockMin,
                FechaVencimiento = SwTieneVencimiento.IsToggled ? DpFechaVencimiento.Date : null,
                ImagenArchivo = imagenFinal,
                Estado = true
            };

            bool eraCreacion = _modoCreacion;
            await productoService.GuardarProductoAsync(producto);

            _configActual.CantidadListasPrecios = Math.Clamp(Math.Max(_configActual.CantidadListasPrecios, maxListaUsada), 1, ListaPrecioHelper.MaxListas);
            _configActual.NombresListasPreciosJson = System.Text.Json.JsonSerializer.Serialize(_nombresListas);
            await cfgService.GuardarConfiguracionAsync(_configActual);

            _imagenArchivoPendiente = null;
            _quitarImagenPendiente = false;

            ConfigurarModoFormulario(activar: false, esCreacion: false);
            await CargarDatosAsync();

            await DisplayAlertAsync(
                eraCreacion ? "Producto creado" : "Guardado",
                eraCreacion
                    ? $"Se registró '{producto.Nombre}' correctamente."
                    : "Producto actualizado correctamente.",
                "Aceptar");
        }
        catch (Exception ex)
        {
            MostrarErrorForm(ex.Message);
        }
    }

    private async void OnEliminarClicked(object? sender, EventArgs e)
    {
        if (_seleccionado is null || _enModoFormulario)
            return;

        var paginaActiva = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
        bool confirmar = await paginaActiva.DisplayAlertAsync(
            "Eliminar Producto",
            $"¿Deseas dar de baja '{_seleccionado.Nombre}'?",
            "Sí, eliminar",
            "Cancelar");

        if (!confirmar)
            return;

        try
        {
            var productoService = ObtenerProductoService();
            if (productoService is null)
                return;

            await productoService.EliminarProductoAsync(_seleccionado.ProductoID);
            _seleccionado = null;
            await CargarDatosAsync();
            await paginaActiva.DisplayAlertAsync("Eliminado", "El producto fue dado de baja correctamente.", "Aceptar");
        }
        catch (Exception ex)
        {
            await paginaActiva.DisplayAlertAsync("Error al eliminar", ex.Message, "Aceptar");
        }
    }

    private void OnAgregarListaClicked(object? sender, EventArgs e)
    {
        if (!_enModoFormulario)
            return;

        int? siguiente = Enumerable.Range(2, ListaPrecioHelper.MaxListas - 1)
            .FirstOrDefault(n => !_listasVisiblesProducto.Contains(n));

        if (siguiente is null or 0)
            return;

        var actuales = LeerListasDesdeFormulario(SwEsPesable.IsToggled);
        _listasVisiblesProducto.Add(siguiente.Value);
        RenderizarFilasListasPrecios(actuales);
    }

    private void OnOfertaToggled(object? sender, ToggledEventArgs e)
    {
        TxtPrecioOferta.IsEnabled = e.Value;
        if (!e.Value)
            TxtPrecioOferta.Text = string.Empty;
    }

    private void OnTieneVencimientoToggled(object? sender, ToggledEventArgs e)
    {
        DpFechaVencimiento.IsEnabled = e.Value;
    }

    private void FormatearCampoEnteroEnVivo(Entry entry, bool permitirCero = true)
    {
        string actual = entry.Text ?? string.Empty;
        if (string.IsNullOrWhiteSpace(actual))
            return;

        int valor = MonedaHelper.LimpiarEntero(actual);
        string formateado = valor == 0 && !permitirCero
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

    private void OnEnteroFormateadoChanged(object? sender, TextChangedEventArgs e)
    {
        if (_actualizandoPrecios || sender is not Entry entry)
            return;

        _actualizandoPrecios = true;
        try
        {
            FormatearCampoEnteroEnVivo(entry);
        }
        finally
        {
            _actualizandoPrecios = false;
        }
    }

    private void OnCostoChanged(object? sender, TextChangedEventArgs e)
    {
        if (_actualizandoPrecios)
            return;

        _actualizandoPrecios = true;
        FormatearCampoEnteroEnVivo(TxtPrecioCosto);
        decimal costo = LeerDecimal(TxtPrecioCosto.Text);
        decimal venta = LeerDecimal(TxtPrecioVenta.Text);
        if (costo > 0m && venta > 0m)
        {
            decimal ventaNeta = venta / FactorIva;
            decimal margen = ((ventaNeta - costo) / costo) * 100m;
            TxtMargenPorcentaje.Text = margen.ToString("0.#", CultureInfo.CurrentCulture);
        }
        _actualizandoPrecios = false;
        RecalcularGananciaPreview();
    }

    private void OnMargenChanged(object? sender, TextChangedEventArgs e)
    {
        if (_actualizandoPrecios)
            return;

        _actualizandoPrecios = true;
        decimal costo = LeerDecimal(TxtPrecioCosto.Text);
        decimal margen = LeerDecimal(TxtMargenPorcentaje.Text);
        if (costo > 0m)
        {
            decimal ventaNeta = costo * (1m + margen / 100m);
            decimal ventaConIva = Math.Round(ventaNeta * FactorIva, 0, MidpointRounding.AwayFromZero);
            TxtPrecioVenta.Text = MonedaHelper.Formatear(ventaConIva, conSigno: false);
        }
        _actualizandoPrecios = false;
        RecalcularGananciaPreview();
    }

    private void OnPrecioVentaChanged(object? sender, TextChangedEventArgs e)
    {
        if (_actualizandoPrecios)
            return;

        _actualizandoPrecios = true;
        FormatearCampoEnteroEnVivo(TxtPrecioVenta);
        decimal costo = LeerDecimal(TxtPrecioCosto.Text);
        decimal venta = LeerDecimal(TxtPrecioVenta.Text);
        if (costo > 0m && venta > 0m)
        {
            decimal ventaNeta = venta / FactorIva;
            decimal margen = ((ventaNeta - costo) / costo) * 100m;
            TxtMargenPorcentaje.Text = margen.ToString("0.#", CultureInfo.CurrentCulture);
        }
        else if (venta <= 0m)
        {
            TxtMargenPorcentaje.Text = "0";
        }
        _actualizandoPrecios = false;
        RecalcularGananciaPreview();
    }

    private void RecalcularGananciaPreview()
    {
        decimal costo = LeerDecimal(TxtPrecioCosto.Text);
        decimal ventaConIva = LeerDecimal(TxtPrecioVenta.Text);

        if (costo <= 0m || ventaConIva <= 0m)
        {
            LblGananciaNetaPreview.Text = "$ 0";
            LblGananciaNetaPreview.TextColor = Color.FromArgb("#64748B");
            return;
        }

        decimal ventaNeta = ventaConIva / FactorIva;
        decimal gananciaNeta = ventaNeta - costo;
        LblGananciaNetaPreview.Text = MonedaHelper.Formatear(Math.Round(gananciaNeta, 0), conSigno: true);
        LblGananciaNetaPreview.TextColor = gananciaNeta >= 0m
            ? Color.FromArgb("#10B981")
            : Color.FromArgb("#EF4444");
    }

    private async void OnSeleccionarImagenArchivoClicked(object? sender, EventArgs e)
    {
        if (!_enModoFormulario)
            return;

        try
        {
            var resultado = await FilePicker.Default.PickAsync(new PickOptions
            {
                PickerTitle = "Seleccionar imagen del producto",
                FileTypes = FilePickerFileType.Images
            });

            if (resultado is null)
                return;

            string nombreDestino = ImagenProductoHelper.ConstruirNombreArchivo(
                TxtCodigoBarra.Text,
                TxtNombre.Text ?? "producto");

            string carpeta = ImagenProductoHelper.ObtenerCarpetaImagenes();
            string rutaDestino = Path.Combine(carpeta, nombreDestino);
            string rutaTemporal = Path.Combine(carpeta, $"{nombreDestino}.{Guid.NewGuid():N}.tmp");

            await using (var origenStream = await resultado.OpenReadAsync())
            await using (var tempStream = new FileStream(
                rutaTemporal,
                FileMode.Create,
                FileAccess.Write,
                FileShare.None))
            {
                await origenStream.CopyToAsync(tempStream);
            }

            File.Move(rutaTemporal, rutaDestino, overwrite: true);

            _imagenArchivoPendiente = nombreDestino;
            _quitarImagenPendiente = false;
            ActualizarPreviewImagen(nombreDestino);
        }
        catch (Exception ex)
        {
            MostrarErrorForm($"No se pudo cargar la imagen: {ex.Message}");
        }
    }

    private async void AbrirBuscadorImagenesAsync(OrigenBusquedaImagen origen)
    {
        if (!_enModoFormulario)
            return;

        var services = Application.Current?.Handler?.MauiContext?.Services
            ?? IPlatformApplication.Current?.Services;
        if (services is null)
            return;

        IServicioBusquedaImagenesProducto scraper = origen == OrigenBusquedaImagen.Jumbo
            ? services.GetRequiredService<JumboScraperService>()
            : services.GetRequiredService<BingImageSearchService>();

        string termino = string.IsNullOrWhiteSpace(TxtNombre.Text)
            ? (TxtCodigoBarra.Text ?? string.Empty)
            : TxtNombre.Text.Trim();

        var modal = new BuscarImagenModal(scraper, termino, TxtCodigoBarra.Text);
        var paginaActiva = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
        await paginaActiva.Navigation.PushModalAsync(modal);

        string? nombreGuardado = await modal.EsperarResultadoAsync();
        if (!string.IsNullOrWhiteSpace(nombreGuardado))
        {
            _imagenArchivoPendiente = nombreGuardado;
            _quitarImagenPendiente = false;
            ActualizarPreviewImagen(nombreGuardado);
        }
    }

    private void OnBuscarImagenJumboClicked(object? sender, EventArgs e) =>
        AbrirBuscadorImagenesAsync(OrigenBusquedaImagen.Jumbo);

    private void OnBuscarImagenWebClicked(object? sender, EventArgs e) =>
        AbrirBuscadorImagenesAsync(OrigenBusquedaImagen.WebBing);

    private void OnQuitarImagenClicked(object? sender, EventArgs e)
    {
        if (!_enModoFormulario)
            return;

        _imagenArchivoPendiente = null;
        _quitarImagenPendiente = true;
        ActualizarPreviewImagen(null);
    }

    private void ActualizarEtiquetasPesable(bool esPesable)
    {
        LblCosto.Text = esPesable ? "Costo Neto / Kg ($)" : "Costo Neto ($)";
        LblPrecioVenta.Text = esPesable ? "Precio Venta Directo / Kg ($)" : "Precio Venta Directo c/IVA ($)";
        LblStockInput.Text = esPesable ? "Stock Actual (gramos)" : "Stock Actual (unidades)";
        LblStockMinimoInput.Text = esPesable ? "Stock Mínimo (gramos, 0=global)" : "Stock Mínimo Alerta (0=global)";
    }

    private void OnEsPesableToggled(object? sender, ToggledEventArgs e)
    {
        ActualizarEtiquetasPesable(e.Value);
        RecalcularGananciaPreview();
    }

    private void OnFiltroChanged(object? sender, EventArgs e)
    {
        if (_enModoFormulario)
            return;

        _limiteActual = TamanoPagina;
        AplicarFiltrosYRenderizar();
    }

    private void OnCargarMasClicked(object? sender, EventArgs e)
    {
        _limiteActual += TamanoPagina;
        AplicarFiltrosYRenderizar();
    }

    private async void OnRecargarClicked(object? sender, EventArgs e)
    {
        if (_enModoFormulario)
            return;

        if (sender is Button btn)
            btn.IsEnabled = false;

        try
        {
            TxtBuscarProducto.TextChanged -= OnFiltroChanged;
            PkrCategoriaFiltro.SelectedIndexChanged -= OnFiltroChanged;

            TxtBuscarProducto.Text = string.Empty;
            if (PkrCategoriaFiltro.ItemsSource is not null)
                PkrCategoriaFiltro.SelectedIndex = 0;

            TxtBuscarProducto.TextChanged += OnFiltroChanged;
            PkrCategoriaFiltro.SelectedIndexChanged += OnFiltroChanged;

            await CargarDatosAsync();
        }
        finally
        {
            if (sender is Button btnFin)
                btnFin.IsEnabled = true;
        }
    }

    private void MostrarErrorForm(string mensaje)
    {
        LblErrorForm.Text = mensaje;
        LblErrorForm.IsVisible = true;
    }

    private static decimal LeerDecimal(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
            return 0m;

        return MonedaHelper.LimpiarEntero(texto);
    }

    private async void OnDesplegarCategoriasClicked(object? sender, EventArgs e)
    {
        if (!_enModoFormulario)
            return;

        var categorias = _productosCache
            .SelectMany(p => p.ObtenerCategoriasTodas())
            .Where(c => !string.IsNullOrWhiteSpace(c)
                     && !string.Equals(c, "Sin asignar", StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (!string.IsNullOrWhiteSpace(_configActual.OrdenCategoriasJson))
        {
            try
            {
                var catsCfg = System.Text.Json.JsonSerializer.Deserialize<List<string>>(_configActual.OrdenCategoriasJson);
                if (catsCfg is not null)
                {
                    foreach (var cc in catsCfg.Where(x => !string.IsNullOrWhiteSpace(x)))
                    {
                        if (!categorias.Contains(cc.Trim(), StringComparer.OrdinalIgnoreCase))
                            categorias.Add(cc.Trim());
                    }
                }
            }
            catch { }
        }

        categorias = categorias.OrderBy(c => c, StringComparer.CurrentCultureIgnoreCase).ToList();
        if (categorias.Count == 0)
            categorias.Add("General");

        var actuales = (TxtCategoria.Text ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(c => !string.Equals(c, "General", StringComparison.OrdinalIgnoreCase)
                     && !string.Equals(c, "Sin asignar", StringComparison.OrdinalIgnoreCase))
            .ToList();

        void AlternarCategoria(string cat)
        {
            int idx = actuales.FindIndex(x => string.Equals(x, cat, StringComparison.OrdinalIgnoreCase));
            if (idx >= 0)
                actuales.RemoveAt(idx);
            else
                actuales.Add(cat);

            TxtCategoria.Text = actuales.Count > 0 ? string.Join(", ", actuales) : "General";
        }

        await MostrarFlyoutConScrollAsync(
            BtnDesplegarCategorias,
            "Agregar o quitar Categoría",
            categorias,
            actuales,
            AlternarCategoria);
    }

    private async Task MostrarFlyoutConScrollAsync(
        Button anchor,
        string titulo,
        IReadOnlyList<string> opciones,
        IReadOnlyList<string> seleccionadas,
        Action<string> onSeleccion)
    {
#if WINDOWS
        if (anchor.Handler?.PlatformView is Microsoft.UI.Xaml.Controls.Button nativeBtn)
        {
            var flyout = new Microsoft.UI.Xaml.Controls.Flyout();
            var stack = new Microsoft.UI.Xaml.Controls.StackPanel
            {
                Spacing = 2,
                MinWidth = 210
            };

            foreach (var op in opciones)
            {
                bool activa = seleccionadas.Contains(op, StringComparer.OrdinalIgnoreCase);
                var btn = new Microsoft.UI.Xaml.Controls.Button
                {
                    Content = activa ? $"✓ {op}" : op,
                    HorizontalAlignment = Microsoft.UI.Xaml.HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = Microsoft.UI.Xaml.HorizontalAlignment.Left,
                    Height = 32,
                    Padding = new Microsoft.UI.Xaml.Thickness(10, 4, 10, 4),
                    Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent),
                    BorderThickness = new Microsoft.UI.Xaml.Thickness(0)
                };
                string opCap = op;
                btn.Click += (_, _) =>
                {
                    onSeleccion(opCap);
                    flyout.Hide();
                };
                stack.Children.Add(btn);
            }

            // Máximo ~10 ítems visibles (10 * 34 = 340 px) y el resto con scroll
            var scroll = new Microsoft.UI.Xaml.Controls.ScrollViewer
            {
                MaxHeight = 340,
                VerticalScrollBarVisibility = Microsoft.UI.Xaml.Controls.ScrollBarVisibility.Auto,
                Content = stack
            };

            flyout.Content = scroll;
            flyout.ShowAt(nativeBtn);
            return;
        }
#endif

        var paginaActiva = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
        string? seleccionada = await paginaActiva.DisplayActionSheetAsync(
            titulo, "Cancelar", null, opciones.ToArray());

        if (!string.IsNullOrWhiteSpace(seleccionada) && seleccionada != "Cancelar")
            onSeleccion(seleccionada);
    }

    private async void OnDesplegarFamiliasClicked(object? sender, EventArgs e)
    {
        if (!_enModoFormulario)
            return;

        var catsActuales = (TxtCategoria.Text ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();

        var familias = _productosCache
            .Where(p => catsActuales.Count == 0 || catsActuales.Any(c => p.PerteneceACategoria(c)))
            .SelectMany(p => p.ObtenerFamiliasTodas())
            .Where(f => !string.IsNullOrWhiteSpace(f)
                     && !string.Equals(f, "Sin asignar", StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (familias.Count == 0)
        {
            familias = _productosCache
                .SelectMany(p => p.ObtenerFamiliasTodas())
                .Where(f => !string.IsNullOrWhiteSpace(f)
                         && !string.Equals(f, "Sin asignar", StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        if (!string.IsNullOrWhiteSpace(_configActual.OrdenFamiliasJson))
        {
            try
            {
                var famsCfg = System.Text.Json.JsonSerializer.Deserialize<List<string>>(_configActual.OrdenFamiliasJson);
                if (famsCfg is not null)
                {
                    foreach (var fc in famsCfg.Where(x => !string.IsNullOrWhiteSpace(x)))
                    {
                        if (!familias.Contains(fc.Trim(), StringComparer.OrdinalIgnoreCase))
                            familias.Add(fc.Trim());
                    }
                }
            }
            catch { }
        }

        familias = familias.OrderBy(f => f, StringComparer.CurrentCultureIgnoreCase).ToList();
        if (familias.Count == 0)
            familias.Add("General");

        var actuales = (TxtFamilia.Text ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(f => !string.Equals(f, "General", StringComparison.OrdinalIgnoreCase)
                     && !string.Equals(f, "Sin asignar", StringComparison.OrdinalIgnoreCase))
            .ToList();

        void AlternarFamilia(string fam)
        {
            int idx = actuales.FindIndex(x => string.Equals(x, fam, StringComparison.OrdinalIgnoreCase));
            if (idx >= 0)
                actuales.RemoveAt(idx);
            else
                actuales.Add(fam);

            TxtFamilia.Text = actuales.Count > 0 ? string.Join(", ", actuales) : "General";
        }

        await MostrarFlyoutConScrollAsync(
            BtnDesplegarFamilias,
            "Agregar o quitar Familia",
            familias,
            actuales,
            AlternarFamilia);
    }
}
