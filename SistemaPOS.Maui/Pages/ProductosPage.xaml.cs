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
    public string SubtituloInfo => $"{Origen.CodigoBarra}  •  {Origen.Categoria} / {Origen.Familia}";
    public string? RutaImagen => ImagenProductoHelper.ResolverRutaLocal(Origen.ImagenArchivo);
    public bool TieneImagen => RutaImagen is not null;
    public ImageSource? ImagenThumbnail => ImagenProductoHelper.CrearImageSource(Origen.ImagenArchivo, maxDimensionPx: 76);

    public string TextoStock => Origen.EsPesable
        ? (Origen.Stock >= 1000 ? $"{(Origen.Stock / 1000.0):0.0} Kg" : $"{Origen.Stock} g")
        : $"{Origen.Stock} un.";

    public Color ColorStock => Origen.Stock > 0
        ? Color.FromArgb("#10B981")
        : Color.FromArgb("#EF4444");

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

    private readonly Usuario? _usuarioActual;
    private List<Producto> _productosCache = [];
    private ProductoFilaVm? _seleccionado;
    private string? _imagenArchivoPendiente;
    private bool _quitarImagenPendiente;

    private bool _modoEdicion;
    private bool _modoCreacion;
    private bool _enModoFormulario => _modoEdicion || _modoCreacion;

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
            var productoService = ObtenerProductoService();
            if (productoService is null)
            {
                LblErrorForm.Text = "No se pudo resolver ProductoService desde el contenedor.";
                LblErrorForm.IsVisible = true;
                return;
            }

            _productosCache = await productoService.ObtenerProductosActivosAsync();
            ActualizarFiltroCategorias();
            AplicarFiltrosYRenderizar();
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Error al cargar productos", ex.Message, "Aceptar");
        }
    }

    private const int TamanoPagina = 100;
    private int _limiteActual = TamanoPagina;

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
                BuscadorHelper.CoincidePorInicioDePalabra(texto, p.Nombre, p.CodigoBarra));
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
            LblSubtituloFormulario.Text = "Selecciona un producto para ver o editar";
            TxtCodigoBarra.Text = string.Empty;
            TxtNombre.Text = string.Empty;
            TxtCategoria.Text = string.Empty;
            TxtFamilia.Text = string.Empty;
            SwEsPesable.IsToggled = false;
            ActualizarEtiquetasPesable(false);
            TxtPrecioCosto.Text = "0";
            TxtPrecioVenta.Text = "0";
            TxtStock.Text = "0";
            RecalcularMargenPreview();
            ActualizarPreviewImagen(null);

            BtnEditarGuardar.IsEnabled = false;
            BtnEditarGuardar.Opacity = 0.45;
            BtnCancelarEliminar.IsEnabled = false;
            BtnCancelarEliminar.Opacity = 0.45;
            return;
        }

        var prod = vm.Origen;
        LblSubtituloFormulario.Text = $"ID #{prod.ProductoID} — {prod.CodigoBarra}";
        TxtCodigoBarra.Text = prod.CodigoBarra;
        TxtNombre.Text = prod.Nombre;
        TxtCategoria.Text = prod.Categoria;
        TxtFamilia.Text = prod.Familia;

        SwEsPesable.IsToggled = prod.EsPesable;
        ActualizarEtiquetasPesable(prod.EsPesable);

        decimal costoInput = prod.EsPesable ? prod.PrecioCosto * 1000m : prod.PrecioCosto;
        decimal ventaInput = prod.EsPesable ? prod.PrecioVenta * 1000m : prod.PrecioVenta;

        TxtPrecioCosto.Text = costoInput > 0m ? costoInput.ToString("0.##", CultureInfo.CurrentCulture) : "0";
        TxtPrecioVenta.Text = ventaInput > 0m ? ventaInput.ToString("0.##", CultureInfo.CurrentCulture) : "0";
        TxtStock.Text = prod.Stock.ToString(CultureInfo.CurrentCulture);
        RecalcularMargenPreview();
        ActualizarPreviewImagen(prod.ImagenArchivo);

        BtnEditarGuardar.IsEnabled = true;
        BtnEditarGuardar.Opacity = 1;
        BtnCancelarEliminar.IsEnabled = true;
        BtnCancelarEliminar.Opacity = 1;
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

    private void ConfigurarModoFormulario(bool activar, bool esCreacion)
    {
        _modoEdicion = activar && !esCreacion;
        _modoCreacion = activar && esCreacion;

        OverlayGrillaBloqueada.IsVisible = activar;
        BtnNuevoProducto.IsEnabled = !activar;

        LblTituloFormulario.Text = _modoCreacion
            ? "Registrar producto"
            : _modoEdicion && _seleccionado is not null
                ? $"Editar Producto #{_seleccionado.ProductoID}"
                : "Detalles del producto";

        if (_modoCreacion)
            LblSubtituloFormulario.Text = "Completa los datos del nuevo producto";

        TxtCodigoBarra.IsReadOnly = !activar;
        TxtNombre.IsReadOnly = !activar;
        TxtCategoria.IsReadOnly = !activar;
        TxtFamilia.IsReadOnly = !activar;
        BtnDesplegarCategorias.IsVisible = activar;
        BtnDesplegarFamilias.IsVisible = activar;

        SwEsPesable.IsEnabled = activar;
        TxtPrecioCosto.IsReadOnly = !activar;
        TxtPrecioVenta.IsReadOnly = !activar;
        TxtStock.IsReadOnly = !activar;

        BtnImagenArchivo.IsEnabled = activar;
        BtnImagenJumbo.IsEnabled = activar;
        BtnImagenWeb.IsEnabled = activar;

        string? archivoVisible = _quitarImagenPendiente
            ? null
            : _imagenArchivoPendiente ?? (_modoCreacion ? null : _seleccionado?.Origen.ImagenArchivo);

        BtnQuitarImagen.IsEnabled = activar && ImagenProductoHelper.ResolverRutaLocal(archivoVisible) is not null;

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
            BtnEditarGuardar.Text = "Editar";
            BtnEditarGuardar.ImageSource = CrearIconoBoton(IconosPos.Editar, Color.FromArgb("#1D4ED8"), Color.FromArgb("#60A5FA"));
            BtnEditarGuardar.SetAppThemeColor(Button.TextColorProperty, Color.FromArgb("#1D4ED8"), Color.FromArgb("#60A5FA"));
            BtnEditarGuardar.SetAppThemeColor(Button.BackgroundColorProperty, Color.FromArgb("#EFF6FF"), Color.FromArgb("#172554"));
            BtnEditarGuardar.IsEnabled = _seleccionado is not null;
            BtnEditarGuardar.Opacity = _seleccionado is not null ? 1 : 0.45;

            BtnCancelarEliminar.Text = "Eliminar";
            BtnCancelarEliminar.ImageSource = CrearIconoBoton(IconosPos.Eliminar, Color.FromArgb("#DC2626"), Color.FromArgb("#FCA5A5"));
            BtnCancelarEliminar.SetAppThemeColor(Button.TextColorProperty, Color.FromArgb("#DC2626"), Color.FromArgb("#FCA5A5"));
            BtnCancelarEliminar.SetAppThemeColor(Button.BackgroundColorProperty, Color.FromArgb("#FEF2F2"), Color.FromArgb("#450A0A"));
            BtnCancelarEliminar.IsEnabled = _seleccionado is not null;
            BtnCancelarEliminar.Opacity = _seleccionado is not null ? 1 : 0.45;
        }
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

    private void OnNuevoProductoClicked(object? sender, EventArgs e)
    {
        if (_enModoFormulario)
            return;

        CvProductos.SelectedItem = null;
        _seleccionado = null;
        _imagenArchivoPendiente = null;
        _quitarImagenPendiente = false;

        TxtCodigoBarra.Text = string.Empty;
        TxtNombre.Text = string.Empty;
        TxtCategoria.Text = "General";
        TxtFamilia.Text = "General";
        SwEsPesable.IsToggled = false;
        ActualizarEtiquetasPesable(false);
        TxtPrecioCosto.Text = "0";
        TxtPrecioVenta.Text = "0";
        TxtStock.Text = "0";
        RecalcularMargenPreview();
        ActualizarPreviewImagen(null);

        ConfigurarModoFormulario(activar: true, esCreacion: true);
        TxtCodigoBarra.Focus();
    }

    private async void OnEditarGuardarClicked(object? sender, EventArgs e)
    {
        if (!_modoCreacion && _seleccionado is null)
            return;

        if (!_enModoFormulario)
        {
            ConfigurarModoFormulario(activar: true, esCreacion: false);
            TxtNombre.Focus();
            return;
        }

        LblErrorForm.IsVisible = false;

        try
        {
            var productoService = ObtenerProductoService();
            if (productoService is null)
            {
                MostrarErrorForm("No se encontró ProductoService.");
                return;
            }

            bool esPesable = SwEsPesable.IsToggled;
            decimal costoIngresado = LeerDecimal(TxtPrecioCosto.Text);
            decimal ventaIngresada = LeerDecimal(TxtPrecioVenta.Text);

            if (!int.TryParse((TxtStock.Text ?? "0").Trim(), out int stock) || stock < 0)
            {
                MostrarErrorForm("El stock debe ser un número entero mayor o igual a 0.");
                return;
            }

            string? imagenFinal = _quitarImagenPendiente
                ? null
                : _imagenArchivoPendiente ?? (_modoCreacion ? null : _seleccionado!.Origen.ImagenArchivo);

            var producto = new Producto
            {
                ProductoID = _modoCreacion ? 0 : _seleccionado!.ProductoID,
                CodigoBarra = TxtCodigoBarra.Text ?? string.Empty,
                Nombre = TxtNombre.Text ?? string.Empty,
                Categoria = TxtCategoria.Text ?? "General",
                Familia = TxtFamilia.Text ?? "General",
                EsPesable = esPesable,
                PrecioCosto = esPesable ? costoIngresado / 1000m : costoIngresado,
                PrecioVenta = esPesable ? ventaIngresada / 1000m : ventaIngresada,
                Stock = stock,
                ImagenArchivo = imagenFinal,
                Estado = true
            };

            bool eraCreacion = _modoCreacion;
            await productoService.GuardarProductoAsync(producto);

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

    private async void OnCancelarEliminarClicked(object? sender, EventArgs e)
    {
        if (_enModoFormulario)
        {
            _imagenArchivoPendiente = null;
            _quitarImagenPendiente = false;
            ConfigurarModoFormulario(activar: false, esCreacion: false);
            MostrarDetalle(_seleccionado);
            return;
        }

        if (_seleccionado is null)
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

    private async void OnBuscarImagenJumboClicked(object? sender, EventArgs e) =>
        AbrirBuscadorImagenesAsync(OrigenBusquedaImagen.Jumbo);

    private async void OnBuscarImagenWebClicked(object? sender, EventArgs e) =>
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
        LblPrecioVenta.Text = esPesable ? "Precio Venta / Kg c/IVA ($)" : "Precio Venta c/IVA ($)";
        LblStockInput.Text = esPesable ? "Stock (gramos)" : "Stock (unidades)";
    }

    private void OnEsPesableToggled(object? sender, ToggledEventArgs e)
    {
        ActualizarEtiquetasPesable(e.Value);
        RecalcularMargenPreview();
    }

    private void OnPreciosChanged(object? sender, TextChangedEventArgs e)
    {
        RecalcularMargenPreview();
    }

    private void RecalcularMargenPreview()
    {
        decimal costo = LeerDecimal(TxtPrecioCosto.Text);
        decimal ventaConIva = LeerDecimal(TxtPrecioVenta.Text);

        if (costo <= 0m || ventaConIva <= 0m)
        {
            LblGananciaNetaPreview.Text = "$ 0";
            LblMargenPorcentajePreview.Text = "0,0%";
            LblMargenPorcentajePreview.TextColor = Color.FromArgb("#64748B");
            return;
        }

        decimal ventaNeta = ventaConIva / FactorIva;
        decimal gananciaNeta = ventaNeta - costo;
        decimal margenPct = (gananciaNeta / costo) * 100m;

        LblGananciaNetaPreview.Text = MonedaHelper.Formatear(Math.Round(gananciaNeta, 0), conSigno: true);
        LblMargenPorcentajePreview.Text = $"{margenPct:0.0}%";
        LblMargenPorcentajePreview.TextColor = gananciaNeta >= 0m
            ? Color.FromArgb("#10B981")
            : Color.FromArgb("#EF4444");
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

        string normalizado = texto.Trim().Replace(" ", string.Empty);

        if (decimal.TryParse(normalizado, NumberStyles.Any, CultureInfo.CurrentCulture, out decimal val))
            return val;

        string sinMiles = normalizado.Replace(".", string.Empty).Replace(",", ".");
        return decimal.TryParse(sinMiles, NumberStyles.Any, CultureInfo.InvariantCulture, out val)
            ? val
            : 0m;
    }

    private async void OnDesplegarCategoriasClicked(object? sender, EventArgs e)
    {
        if (!_enModoFormulario)
            return;

        var categorias = _productosCache
            .Select(p => p.Categoria)
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(c => c)
            .ToList();

        if (categorias.Count == 0)
            categorias.Add("General");

#if WINDOWS
        if (BtnDesplegarCategorias.Handler?.PlatformView is Microsoft.UI.Xaml.Controls.Button nativeBtn)
        {
            var flyout = new Microsoft.UI.Xaml.Controls.MenuFlyout();
            foreach (var cat in categorias)
            {
                var item = new Microsoft.UI.Xaml.Controls.MenuFlyoutItem { Text = cat };
                item.Click += (_, _) => TxtCategoria.Text = cat;
                flyout.Items.Add(item);
            }
            flyout.ShowAt(nativeBtn);
            return;
        }
#endif

        var paginaActiva = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
        string? seleccionada = await paginaActiva.DisplayActionSheetAsync(
            "Seleccionar Categoría", "Cancelar", null, categorias.ToArray());

        if (!string.IsNullOrWhiteSpace(seleccionada) && seleccionada != "Cancelar")
            TxtCategoria.Text = seleccionada;
    }

    private async void OnDesplegarFamiliasClicked(object? sender, EventArgs e)
    {
        if (!_enModoFormulario)
            return;

        string catActual = (TxtCategoria.Text ?? string.Empty).Trim();

        var familias = _productosCache
            .Where(p => string.IsNullOrWhiteSpace(catActual) ||
                        string.Equals(p.Categoria, catActual, StringComparison.OrdinalIgnoreCase))
            .Select(p => p.Familia)
            .Where(f => !string.IsNullOrWhiteSpace(f))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(f => f)
            .ToList();

        if (familias.Count == 0)
        {
            familias = _productosCache
                .Select(p => p.Familia)
                .Where(f => !string.IsNullOrWhiteSpace(f))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(f => f)
                .ToList();
        }

        if (familias.Count == 0)
            familias.Add("General");

#if WINDOWS
        if (BtnDesplegarFamilias.Handler?.PlatformView is Microsoft.UI.Xaml.Controls.Button nativeBtn)
        {
            var flyout = new Microsoft.UI.Xaml.Controls.MenuFlyout();
            foreach (var fam in familias)
            {
                var item = new Microsoft.UI.Xaml.Controls.MenuFlyoutItem { Text = fam };
                item.Click += (_, _) => TxtFamilia.Text = fam;
                flyout.Items.Add(item);
            }
            flyout.ShowAt(nativeBtn);
            return;
        }
#endif

        var paginaActiva = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
        string? seleccionada = await paginaActiva.DisplayActionSheetAsync(
            "Seleccionar Familia", "Cancelar", null, familias.ToArray());

        if (!string.IsNullOrWhiteSpace(seleccionada) && seleccionada != "Cancelar")
            TxtFamilia.Text = seleccionada;
    }
}