using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.Controls.Shapes;
using SistemaPOS.Core.Helpers;
using SistemaPOS.Core.Models;
using SistemaPOS.Core.Services;
using SistemaPOS.Maui.Helpers;

namespace SistemaPOS.Maui.Pages;

public sealed class CatalogoArrastreVm
{
    public required Producto Origen { get; init; }
    public int ProductoID => Origen.ProductoID;
    public string Nombre => Origen.Nombre;
    public string Subtitulo => string.IsNullOrWhiteSpace(Origen.Categoria) ||
        string.Equals(Origen.Categoria, "Sin asignar", StringComparison.OrdinalIgnoreCase)
        ? "Sin asignar"
        : $"{Origen.Categoria} / {Origen.Familia}";
    public string PrecioTexto => Origen.EsPesable
        ? $"{MonedaHelper.Formatear(Origen.PrecioVenta * 1000m, conSigno: true)}/Kg"
        : MonedaHelper.Formatear(Origen.PrecioVenta, conSigno: true);
    public ImageSource? Imagen => ImagenProductoHelper.CrearImageSource(Origen.ImagenArchivo, maxDimensionPx: 76);
}

public partial class ConfiguracionPage : ContentPage
{
    private enum TabConfig { OrdenPos, Empresa, Parametros, Despacho }
    private List<TarifaDespachoComuna> _tarifasDespacho = [];

    private readonly Usuario? _usuarioActual;
    private ConfiguracionPos _configActual = new();
    private List<Producto> _todosProductos = [];
    private Dictionary<int, int> _conteoBoletas = [];
    private List<string> _ordenCategorias = [];
    private List<string> _ordenFamilias = [];
    private List<int> _ordenCustomProductosIds = [];
    private List<string> _ordenCustomCategorias = [];
    private List<string> _ordenCustomFamilias = [];
    private string _modoOrdenActual = "Personalizado";
    private readonly Dictionary<int, (string Categoria, string Familia, string? CategoriasExtraJson, string? FamiliasPorCategoriaJson)> _asignacionesPendientes = [];

    private string _categoriaActiva = string.Empty;
    private string _familiaActiva = string.Empty;
    private Dictionary<string, string> _coloresCategorias = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, List<int>> _ordenPorCategoria = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, HashSet<string>> _familiasManualesPorCat = new(StringComparer.OrdinalIgnoreCase);
    private bool _verSinAsignar = true;
    private TabConfig _tabActual = TabConfig.OrdenPos;

    private string? _categoriaArrastrada;
    private string? _familiaArrastrada;
    private Producto? _productoArrastrado;
    private bool _formateandoCampoEmpresa;

    public ConfiguracionPage(Usuario? usuario = null)
    {
        _usuarioActual = usuario;
        InitializeComponent();
        PkrAnchoTicket.ItemsSource = new List<string> { "80 mm (Estándar)", "58 mm (Compacta)" };
        PkrAnchoTicket.SelectedIndex = 0;
        ActualizarEstilosTabs();
        ActualizarEstilosCatalogoTabs();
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

            using var scope = scopeFactory.CreateScope();
            var cfgService = scope.ServiceProvider.GetRequiredService<ConfiguracionService>();
            var prodService = scope.ServiceProvider.GetRequiredService<ProductoService>();

            _configActual = await cfgService.ObtenerConfiguracionAsync();
            _conteoBoletas = await cfgService.ObtenerConteoBoletasPorProductoAsync();

            var productosDb = await prodService.ObtenerProductosActivosAsync();
            var productosCustom = ConfiguracionService.AplicarOrdenProductos(productosDb, _configActual.OrdenProductosJson);
            _ordenCustomProductosIds = productosCustom.Select(p => p.ProductoID).ToList();

            var cats = productosCustom
                .SelectMany(p => p.ObtenerCategoriasTodas())
                .Where(c => !string.IsNullOrWhiteSpace(c)
                         && !string.Equals(c, "General", StringComparison.OrdinalIgnoreCase)
                         && !string.Equals(c, "Sin asignar", StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(c => c)
                .ToList();
            if (!string.IsNullOrWhiteSpace(_configActual.OrdenCategoriasJson))
            {
                try
                {
                    var guardadas = System.Text.Json.JsonSerializer.Deserialize<List<string>>(_configActual.OrdenCategoriasJson);
                    if (guardadas is not null)
                    {
                        foreach (var g in guardadas.Where(x => !string.IsNullOrWhiteSpace(x)))
                        {
                            if (!cats.Contains(g.Trim(), StringComparer.OrdinalIgnoreCase))
                                cats.Add(g.Trim());
                        }
                    }
                }
                catch { }
            }
            _ordenCustomCategorias = ConfiguracionService.AplicarOrdenStrings(cats, _configActual.OrdenCategoriasJson);

            _coloresCategorias = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (!string.IsNullOrWhiteSpace(_configActual.ColoresCategoriasJson))
            {
                try
                {
                    var dict = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(_configActual.ColoresCategoriasJson);
                    if (dict is not null)
                    {
                        foreach (var kv in dict)
                            _coloresCategorias[kv.Key] = kv.Value;
                    }
                }
                catch { }
            }

            _ordenPorCategoria = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);
            if (!string.IsNullOrWhiteSpace(_configActual.OrdenProductosPorCategoriaJson))
            {
                try
                {
                    var dictOrd = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, List<int>>>(_configActual.OrdenProductosPorCategoriaJson);
                    if (dictOrd is not null)
                    {
                        foreach (var kv in dictOrd)
                            _ordenPorCategoria[kv.Key] = kv.Value;
                    }
                }
                catch { }
            }

            var fams = productosCustom
                .Select(p => p.Familia?.Trim() ?? string.Empty)
                .Where(f => !string.IsNullOrWhiteSpace(f)
                         && !string.Equals(f, "Todas", StringComparison.OrdinalIgnoreCase)
                         && !string.Equals(f, "General", StringComparison.OrdinalIgnoreCase)
                         && !string.Equals(f, "Sin asignar", StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(f => f)
                .ToList();
            if (!string.IsNullOrWhiteSpace(_configActual.OrdenFamiliasJson))
            {
                try
                {
                    var famsGuardadas = System.Text.Json.JsonSerializer.Deserialize<List<string>>(_configActual.OrdenFamiliasJson);
                    if (famsGuardadas is not null)
                    {
                        foreach (var fg in famsGuardadas.Where(x => !string.IsNullOrWhiteSpace(x)))
                        {
                            if (!fams.Contains(fg.Trim(), StringComparer.OrdinalIgnoreCase))
                                fams.Add(fg.Trim());
                        }
                    }
                }
                catch { }
            }
            _ordenCustomFamilias = ConfiguracionService.AplicarOrdenStrings(fams, _configActual.OrdenFamiliasJson);

            _todosProductos = [.. productosCustom];
            _ordenCategorias = [.. _ordenCustomCategorias];
            _ordenFamilias = [.. _ordenCustomFamilias];

            _modoOrdenActual = "Personalizado";
            AplicarModoOrdenEnVista(_modoOrdenActual);

            if (string.IsNullOrWhiteSpace(_categoriaActiva) || !_ordenCategorias.Contains(_categoriaActiva, StringComparer.OrdinalIgnoreCase))
                _categoriaActiva = _ordenCategorias.FirstOrDefault() ?? string.Empty;

            SwMostrarGeneral.IsToggled = _configActual.MostrarGeneralYTodasPos;
            _asignacionesPendientes.Clear();

            CargarCamposEmpresaYParametros();
            RenderizarTodoDisenadorPos();
        }
        catch (Exception ex)
        {
            var pagina = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
            await pagina.DisplayAlertAsync("Configuración", $"Error al cargar configuración: {ex.Message}", "Aceptar");
        }
    }

    private void RenderizarTodoDisenadorPos()
    {
        RenderizarCategoriasPos();
        RenderizarFamiliasPos();
        RenderizarTarjetasProductosPos();
        RenderizarCatalogoDerecho();
    }

    private static readonly string[] PaletaColoresCategoria =
    [
        "#7C3AED", // Morado
        "#2563EB", // Azul
        "#0EA5E9", // Celeste
        "#14B8A6", // Turquesa
        "#16A34A", // Verde
        "#EAB308", // Amarillo / Dorado
        "#F97316", // Naranja
        "#EF4444", // Rojo
        "#EC4899", // Fucsia
        "#78350F", // Café
        "#334155"  // Pizarra
    ];

    private void RenderizarSelectorColoresCategoria()
    {
        ContenedorColoresCategoria.Children.Clear();
        bool hayCat = !string.IsNullOrWhiteSpace(_categoriaActiva);
        BarraColorCategoria.IsVisible = hayCat;
        if (!hayCat)
            return;

        LblColorCategoriaTitulo.Text = $"Color '{_categoriaActiva}':";
        string? colorActual = _coloresCategorias.TryGetValue(_categoriaActiva, out var cHex) ? cHex : null;

        foreach (string hex in PaletaColoresCategoria)
        {
            bool seleccionado = string.Equals(colorActual, hex, StringComparison.OrdinalIgnoreCase);
            var btnColor = new Button
            {
                WidthRequest = 22,
                HeightRequest = 22,
                CornerRadius = 11,
                Padding = 0,
                BackgroundColor = Color.FromArgb(hex),
                BorderColor = seleccionado ? Colors.White : Colors.Transparent,
                BorderWidth = seleccionado ? 2.5 : 0
            };
            string hexCap = hex;
            btnColor.Clicked += (_, _) =>
            {
                _coloresCategorias[_categoriaActiva] = hexCap;
                RenderizarCategoriasPos();
            };
            ContenedorColoresCategoria.Children.Add(btnColor);
        }

        var btnHex = new Button
        {
            Text = "#Hex",
            HeightRequest = 22,
            Padding = new Thickness(7, 0),
            CornerRadius = 6,
            FontSize = 10,
            FontAttributes = FontAttributes.Bold,
            BackgroundColor = Color.FromArgb("#DBEAFE"),
            TextColor = Color.FromArgb("#1D4ED8")
        };
        btnHex.Clicked += async (_, _) =>
        {
            var pagina = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
            string? entrada = await pagina.DisplayPromptAsync(
                "Color Personalizado",
                $"Ingresa un código hexadecimal para '{_categoriaActiva}' (ej: #FF5733):",
                accept: "Aplicar",
                cancel: "Cancelar",
                initialValue: colorActual ?? "#7C3AED",
                maxLength: 7);

            if (string.IsNullOrWhiteSpace(entrada))
                return;

            string limpio = entrada.Trim();
            if (!limpio.StartsWith('#'))
                limpio = "#" + limpio;

            try
            {
                _ = Color.FromArgb(limpio);
                _coloresCategorias[_categoriaActiva] = limpio;
                RenderizarCategoriasPos();
            }
            catch
            {
                await pagina.DisplayAlertAsync("Color inválido", "Usa formato hexadecimal válido, por ejemplo #FF5733.", "Aceptar");
            }
        };
        ContenedorColoresCategoria.Children.Add(btnHex);

        var btnReset = new Button
        {
            Text = "Auto",
            HeightRequest = 22,
            Padding = new Thickness(7, 0),
            CornerRadius = 6,
            FontSize = 10,
            BackgroundColor = Color.FromArgb("#E2E8F0"),
            TextColor = Color.FromArgb("#334155")
        };
        btnReset.Clicked += (_, _) =>
        {
            _coloresCategorias.Remove(_categoriaActiva);
            RenderizarCategoriasPos();
        };
        ContenedorColoresCategoria.Children.Add(btnReset);
    }

    private static void AgregarAnimacionPildora(Border border)
    {
        var pointer = new PointerGestureRecognizer();
        pointer.PointerEntered += async (_, _) =>
        {
            border.Opacity = 0.88;
            await border.ScaleToAsync(1.04, 70, Easing.CubicOut);
        };
        pointer.PointerExited += async (_, _) =>
        {
            border.Opacity = 1.0;
            await border.ScaleToAsync(1.0, 70, Easing.CubicOut);
        };
        border.GestureRecognizers.Add(pointer);
    }

    private void RenderizarCategoriasPos()
    {
        FlexCategoriasPos.Children.Clear();
        RenderizarSelectorColoresCategoria();

        foreach (string cat in _ordenCategorias)
        {
            bool activa = string.Equals(cat, _categoriaActiva, StringComparison.OrdinalIgnoreCase);
            string colorHex = _coloresCategorias.TryGetValue(cat, out var customHex) && !string.IsNullOrWhiteSpace(customHex)
                ? customHex
                : "#7C3AED";
            var colorCat = Color.FromArgb(colorHex);

            var border = new Border
            {
                Padding = new Thickness(12, 6),
                Margin = new Thickness(0, 0, 8, 6),
                StrokeShape = new RoundRectangle { CornerRadius = 16 },
                StrokeThickness = 1.5,
                BackgroundColor = activa ? colorCat : Colors.Transparent
            };

            if (!activa)
            {
                border.BackgroundColor = colorCat.WithAlpha(0.12f);
                border.Stroke = colorCat.WithAlpha(0.55f);
            }
            else
            {
                border.Stroke = colorCat;
            }

            var lbl = new Label
            {
                Text = cat,
                FontSize = 12,
                FontAttributes = FontAttributes.Bold,
                InputTransparent = true,
                TextColor = activa ? Colors.White : colorCat
            };

            border.Content = lbl;

            var tap = new TapGestureRecognizer();
            tap.Tapped += async (_, _) =>
            {
                await border.ScaleToAsync(0.93, 55, Easing.CubicOut);
                await border.ScaleToAsync(1.0, 70, Easing.CubicOut);
                _categoriaActiva = cat;
                _familiaActiva = string.Empty;
                RenderizarTodoDisenadorPos();
            };
            border.GestureRecognizers.Add(tap);
            AgregarAnimacionPildora(border);

            var drag = new DragGestureRecognizer { CanDrag = true };
            drag.DragStarting += (_, _) =>
            {
                _categoriaArrastrada = cat;
                _familiaArrastrada = null;
                _productoArrastrado = null;
            };
            border.GestureRecognizers.Add(drag);

            var drop = new DropGestureRecognizer { AllowDrop = true };
            drop.Drop += (_, _) =>
            {
                if (_categoriaArrastrada is not null && !string.Equals(_categoriaArrastrada, cat, StringComparison.OrdinalIgnoreCase))
                {
                    int idxO = _ordenCategorias.IndexOf(_categoriaArrastrada);
                    int idxD = _ordenCategorias.IndexOf(cat);
                    if (idxO >= 0 && idxD >= 0)
                    {
                        _ordenCategorias.RemoveAt(idxO);
                        _ordenCategorias.Insert(idxD, _categoriaArrastrada);
                        SincronizarOrdenPersonalizadoDesdeVista();
                        RenderizarTodoDisenadorPos();
                    }
                }
                else if (_productoArrastrado is not null)
                {
                    AsignarProductoACategoria(_productoArrastrado, cat, string.Empty);
                }
                LimpiarArrastre();
            };
            border.GestureRecognizers.Add(drop);

            FlexCategoriasPos.Children.Add(border);
        }
    }

    private void RenderizarFamiliasPos()
    {
        FlexFamiliasPos.Children.Clear();

        if (string.IsNullOrWhiteSpace(_categoriaActiva))
        {
            FlexFamiliasPos.IsVisible = false;
            return;
        }

        var familiasDeCat = _todosProductos
            .Where(p => p.PerteneceACategoria(_categoriaActiva))
            .Select(p => p.ObtenerFamiliaEnCategoria(_categoriaActiva)?.Trim() ?? string.Empty)
            .Where(f => !string.IsNullOrWhiteSpace(f)
                     && !string.Equals(f, "Todas", StringComparison.OrdinalIgnoreCase)
                     && !string.Equals(f, "Sin asignar", StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var ordenadas = _ordenFamilias
            .Where(f => familiasDeCat.Contains(f, StringComparer.OrdinalIgnoreCase))
            .ToList();
        foreach (var f in familiasDeCat)
        {
            if (!ordenadas.Contains(f, StringComparer.OrdinalIgnoreCase))
                ordenadas.Add(f);
        }
        if (_familiasManualesPorCat.TryGetValue(_categoriaActiva, out var famsMan))
        {
            foreach (var fm in famsMan)
            {
                if (!ordenadas.Contains(fm, StringComparer.OrdinalIgnoreCase))
                    ordenadas.Add(fm);
            }
        }

        bool haySeleccion = !string.IsNullOrWhiteSpace(_categoriaActiva) || !string.IsNullOrWhiteSpace(_familiaActiva);
        BtnEditarCatFamPos.IsEnabled = haySeleccion;
        BtnEliminarCatFamPos.IsEnabled = haySeleccion;

        FlexFamiliasPos.IsVisible = ordenadas.Count > 0;

        foreach (string fam in ordenadas)
        {
            bool activa = string.Equals(fam, _familiaActiva, StringComparison.OrdinalIgnoreCase);

            var border = new Border
            {
                Padding = new Thickness(11, 5),
                Margin = new Thickness(0, 0, 7, 5),
                StrokeShape = new RoundRectangle { CornerRadius = 14 },
                StrokeThickness = 1
            };

            if (activa)
            {
                border.BackgroundColor = Color.FromArgb("#0F172A");
                border.Stroke = Color.FromArgb("#2563EB");
            }
            else
            {
                border.SetAppThemeColor(Border.BackgroundColorProperty, Color.FromArgb("#E2E8F0"), Color.FromArgb("#334155"));
                border.StrokeThickness = 0;
            }

            var lbl = new Label
            {
                Text = fam,
                FontSize = 11.5,
                FontAttributes = FontAttributes.Bold,
                InputTransparent = true,
                TextColor = activa ? Colors.White : Color.FromArgb("#334155")
            };
            if (!activa)
                lbl.SetAppThemeColor(Label.TextColorProperty, Color.FromArgb("#334155"), Color.FromArgb("#E2E8F0"));

            border.Content = lbl;

            var tap = new TapGestureRecognizer();
            tap.Tapped += async (_, _) =>
            {
                await border.ScaleToAsync(0.93, 55, Easing.CubicOut);
                await border.ScaleToAsync(1.0, 70, Easing.CubicOut);
                _familiaActiva = string.Equals(_familiaActiva, fam, StringComparison.OrdinalIgnoreCase)
                    ? string.Empty
                    : fam;
                RenderizarTodoDisenadorPos();
            };
            border.GestureRecognizers.Add(tap);
            AgregarAnimacionPildora(border);

            var drag = new DragGestureRecognizer { CanDrag = true };
            drag.DragStarting += (_, _) =>
            {
                _familiaArrastrada = fam;
                _categoriaArrastrada = null;
                _productoArrastrado = null;
            };
            border.GestureRecognizers.Add(drag);

            var drop = new DropGestureRecognizer { AllowDrop = true };
            drop.Drop += (_, _) =>
            {
                if (_familiaArrastrada is not null && !string.Equals(_familiaArrastrada, fam, StringComparison.OrdinalIgnoreCase))
                {
                    int idxO = _ordenFamilias.IndexOf(_familiaArrastrada);
                    int idxD = _ordenFamilias.IndexOf(fam);
                    if (idxO >= 0 && idxD >= 0)
                    {
                        _ordenFamilias.RemoveAt(idxO);
                        _ordenFamilias.Insert(idxD, _familiaArrastrada);
                        SincronizarOrdenPersonalizadoDesdeVista();
                        RenderizarTodoDisenadorPos();
                    }
                }
                else if (_productoArrastrado is not null)
                {
                    AsignarProductoACategoria(_productoArrastrado, _categoriaActiva, fam);
                }
                LimpiarArrastre();
            };
            border.GestureRecognizers.Add(drop);

            FlexFamiliasPos.Children.Add(border);
        }
    }

    private List<Producto> ObtenerProductosVisiblesEnTablero()
    {
        var filtrados = _todosProductos.Where(p =>
        {
            if (string.Equals(p.Categoria, "Sin asignar", StringComparison.OrdinalIgnoreCase))
                return false;

            if (!string.IsNullOrWhiteSpace(_categoriaActiva) &&
                !p.PerteneceACategoria(_categoriaActiva))
                return false;

            if (!string.IsNullOrWhiteSpace(_familiaActiva) &&
                !string.Equals(p.ObtenerFamiliaEnCategoria(_categoriaActiva)?.Trim(), _familiaActiva, StringComparison.OrdinalIgnoreCase))
                return false;

            return true;
        }).ToList();

        if (_modoOrdenActual == "Personalizado" &&
            !string.IsNullOrWhiteSpace(_categoriaActiva) &&
            _ordenPorCategoria.TryGetValue(_categoriaActiva, out var idsCat) &&
            idsCat.Count > 0)
        {
            return ConfiguracionService.AplicarOrdenProductos(filtrados, System.Text.Json.JsonSerializer.Serialize(idsCat));
        }

        return filtrados;
    }

    private void RenderizarTarjetasProductosPos()
    {
        FlexProductosPos.Children.Clear();
        var visibles = ObtenerProductosVisiblesEnTablero();

        LblTituloTableroPos.Text = string.IsNullOrWhiteSpace(_familiaActiva)
            ? $"PRODUCTOS EN {_categoriaActiva.ToUpperInvariant()} (arrastra para reordenar)"
            : $"PRODUCTOS EN {_categoriaActiva.ToUpperInvariant()} / {_familiaActiva.ToUpperInvariant()}";
        LblEstadoOrden.Text = $"{visibles.Count} producto(s)";

        foreach (var prod in visibles)
            FlexProductosPos.Children.Add(CrearTarjetaProductoOrden(prod));
    }

    private Border CrearTarjetaProductoOrden(Producto prod)
    {
        var card = new Border
        {
            WidthRequest = 160,
            Padding = new Thickness(10, 10, 10, 10),
            Margin = new Thickness(4, 0, 10, 12),
            StrokeShape = new RoundRectangle { CornerRadius = 14 },
            StrokeThickness = 1
        };
        card.SetAppThemeColor(Border.BackgroundColorProperty, Colors.White, Color.FromArgb("#1E293B"));
        card.SetAppThemeColor(Border.StrokeProperty, Color.FromArgb("#E2E8F0"), Color.FromArgb("#334155"));

        var grid = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Auto)
            },
            RowSpacing = 5
        };

        // Badge boletas + botón quitar (sin asignar)
        var topRow = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) }
        };
        int boletas = _conteoBoletas.GetValueOrDefault(prod.ProductoID, 0);
        var lblBoletas = new Label
        {
            Text = $"{boletas} bol.",
            FontSize = 10,
            FontAttributes = FontAttributes.Bold,
            TextColor = Color.FromArgb("#10B981"),
            VerticalOptions = LayoutOptions.Center,
            InputTransparent = true
        };
        var btnQuitar = new Button
        {
            Text = "×",
            WidthRequest = 24,
            HeightRequest = 24,
            Padding = new Thickness(0),
            CornerRadius = 12,
            FontSize = 12,
            BackgroundColor = Color.FromArgb("#FEE2E2"),
            TextColor = Color.FromArgb("#DC2626")
        };
        btnQuitar.Clicked += (_, _) => QuitarProductoDeCategoria(prod);
        topRow.Add(lblBoletas, 0, 0);
        topRow.Add(btnQuitar, 1, 0);
        grid.Add(topRow, 0, 0);

        // Imagen
        var imgSource = ImagenProductoHelper.CrearImageSource(prod.ImagenArchivo, maxDimensionPx: 140);
        View vistaImg = imgSource is not null
            ? new Image
            {
                Source = imgSource,
                Aspect = Aspect.AspectFit,
                HeightRequest = 76,
                HorizontalOptions = LayoutOptions.Center,
                InputTransparent = true
            }
            : new Label
            {
                Text = IconosPos.Paquete,
                FontFamily = IconosPos.FontFamily,
                FontSize = 30,
                HeightRequest = 76,
                HorizontalTextAlignment = TextAlignment.Center,
                VerticalTextAlignment = TextAlignment.Center,
                TextColor = Color.FromArgb("#3B82F6"),
                InputTransparent = true
            };
        grid.Add(vistaImg, 0, 1);

        var lblNombre = new Label
        {
            Text = prod.Nombre,
            FontSize = 12,
            FontAttributes = FontAttributes.Bold,
            LineBreakMode = LineBreakMode.TailTruncation,
            MaxLines = 2,
            HorizontalTextAlignment = TextAlignment.Center,
            InputTransparent = true
        };
        lblNombre.SetAppThemeColor(Label.TextColorProperty, Color.FromArgb("#0F172A"), Colors.White);
        grid.Add(lblNombre, 0, 2);

        string precioTxt = prod.EsPesable
            ? $"{MonedaHelper.Formatear(prod.PrecioVenta * 1000m, conSigno: true)}/Kg"
            : MonedaHelper.Formatear(prod.PrecioVenta, conSigno: true);
        var lblPrecio = new Label
        {
            Text = precioTxt,
            FontSize = 13,
            FontAttributes = FontAttributes.Bold,
            HorizontalTextAlignment = TextAlignment.Center,
            InputTransparent = true
        };
        lblPrecio.SetAppThemeColor(Label.TextColorProperty, Color.FromArgb("#1D4ED8"), Color.FromArgb("#60A5FA"));
        grid.Add(lblPrecio, 0, 3);

        card.Content = grid;

        var drag = new DragGestureRecognizer { CanDrag = true };
        drag.DragStarting += (_, _) =>
        {
            _productoArrastrado = prod;
            _categoriaArrastrada = null;
            _familiaArrastrada = null;
        };
        card.GestureRecognizers.Add(drag);

        var drop = new DropGestureRecognizer { AllowDrop = true };
        drop.Drop += (_, _) =>
        {
            if (_productoArrastrado is not null && _productoArrastrado.ProductoID != prod.ProductoID)
            {
                MoverOAsignarProductoSobre(_productoArrastrado, prod);
            }
            LimpiarArrastre();
        };
        card.GestureRecognizers.Add(drop);

        return card;
    }

    private void RenderizarCatalogoDerecho()
    {
        var sinAsignar = _todosProductos
            .Where(p => string.IsNullOrWhiteSpace(p.Categoria)
                     || string.Equals(p.Categoria, "General", StringComparison.OrdinalIgnoreCase)
                     || string.Equals(p.Categoria, "Sin asignar", StringComparison.OrdinalIgnoreCase))
            .ToList();

        BtnCatSinAsignar.Text = $"Sin Asignar ({sinAsignar.Count})";
        BtnCatTodos.Text = $"Todos ({_todosProductos.Count})";

        var fuente = _verSinAsignar ? sinAsignar : _todosProductos;
        string filtro = TxtBuscarCatalogoPos.Text?.Trim() ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(filtro))
        {
            fuente = fuente
                .Where(p => BuscadorHelper.CoincidePorInicioDePalabra(filtro, p.Nombre, p.CodigoBarra, p.Categoria, p.Familia))
                .ToList();
        }

        CvCatalogoPos.ItemsSource = fuente
            .Select(p => new CatalogoArrastreVm { Origen = p })
            .ToList();
    }

    private void OnCatalogoDragStarting(object? sender, DragStartingEventArgs e)
    {
        if (sender is BindableObject { BindingContext: CatalogoArrastreVm vm })
        {
            _productoArrastrado = vm.Origen;
            _categoriaArrastrada = null;
            _familiaArrastrada = null;
        }
    }

    private void OnDropEnTableroProductos(object? sender, DropEventArgs e)
    {
        if (_productoArrastrado is not null && !string.IsNullOrWhiteSpace(_categoriaActiva))
        {
            AsignarProductoACategoria(_productoArrastrado, _categoriaActiva, _familiaActiva);
        }
        LimpiarArrastre();
    }

    private void MoverOAsignarProductoSobre(Producto origen, Producto destino)
    {
        if (!string.IsNullOrWhiteSpace(_categoriaActiva) && !origen.PerteneceACategoria(_categoriaActiva))
        {
            string? famDestino = string.IsNullOrWhiteSpace(_familiaActiva)
                ? destino.ObtenerFamiliaEnCategoria(_categoriaActiva)
                : _familiaActiva;
            origen.AgregarACategoria(_categoriaActiva, famDestino);
            _asignacionesPendientes[origen.ProductoID] = (origen.Categoria, origen.Familia, origen.CategoriasExtraJson, origen.FamiliasPorCategoriaJson);
        }
        else if (!string.IsNullOrWhiteSpace(_categoriaActiva) &&
                 !string.IsNullOrWhiteSpace(_familiaActiva) &&
                 !string.Equals(origen.ObtenerFamiliaEnCategoria(_categoriaActiva)?.Trim(), _familiaActiva, StringComparison.OrdinalIgnoreCase))
        {
            origen.AsignarFamiliaEnCategoria(_categoriaActiva, _familiaActiva);
            _asignacionesPendientes[origen.ProductoID] = (origen.Categoria, origen.Familia, origen.CategoriasExtraJson, origen.FamiliasPorCategoriaJson);
        }

        if (!string.IsNullOrWhiteSpace(_categoriaActiva))
        {
            var listaActual = ObtenerProductosVisiblesEnTablero().Select(p => p.ProductoID).ToList();
            if (!listaActual.Contains(origen.ProductoID))
                listaActual.Add(origen.ProductoID);

            int idxO = listaActual.IndexOf(origen.ProductoID);
            int idxD = listaActual.IndexOf(destino.ProductoID);
            if (idxO >= 0 && idxD >= 0)
            {
                listaActual.RemoveAt(idxO);
                listaActual.Insert(idxD, origen.ProductoID);
                _ordenPorCategoria[_categoriaActiva] = listaActual;
                _modoOrdenActual = "Personalizado";
            }
        }
        else
        {
            int idxO = _todosProductos.IndexOf(origen);
            int idxD = _todosProductos.IndexOf(destino);
            if (idxO >= 0 && idxD >= 0)
            {
                _todosProductos.RemoveAt(idxO);
                _todosProductos.Insert(idxD, origen);
                SincronizarOrdenPersonalizadoDesdeVista();
            }
        }

        RenderizarTodoDisenadorPos();
    }

    private void AsignarProductoACategoria(Producto prod, string categoria, string familia)
    {
        prod.AgregarACategoria(categoria, string.IsNullOrWhiteSpace(familia) ? null : familia);
        _asignacionesPendientes[prod.ProductoID] = (prod.Categoria, prod.Familia, prod.CategoriasExtraJson, prod.FamiliasPorCategoriaJson);
        RenderizarTodoDisenadorPos();
    }

    private void QuitarProductoDeCategoria(Producto prod)
    {
        if (!string.IsNullOrWhiteSpace(_categoriaActiva))
        {
            prod.QuitarDeCategoria(_categoriaActiva);
        }
        else
        {
            prod.Categoria = "Sin asignar";
            prod.CategoriasExtraJson = "[]";
            prod.Familia = "Sin asignar";
            prod.FamiliasPorCategoriaJson = "{}";
        }

        _asignacionesPendientes[prod.ProductoID] = (prod.Categoria, prod.Familia, prod.CategoriasExtraJson, prod.FamiliasPorCategoriaJson);
        RenderizarTodoDisenadorPos();
    }

    private async void OnAgregarCategoriaPosClicked(object? sender, EventArgs e)
    {
        var pagina = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
        string? nombre = await pagina.DisplayPromptAsync(
            "Nueva Categoría",
            "Ingresa el nombre de la categoría para el Punto de Venta:",
            accept: "Crear",
            cancel: "Cancelar",
            placeholder: "Ej: Promociones");

        if (string.IsNullOrWhiteSpace(nombre))
            return;

        string limpia = nombre.Trim();
        if (!_ordenCustomCategorias.Contains(limpia, StringComparer.OrdinalIgnoreCase))
            _ordenCustomCategorias.Add(limpia);
        if (!_ordenCategorias.Contains(limpia, StringComparer.OrdinalIgnoreCase))
            _ordenCategorias.Add(limpia);

        _categoriaActiva = limpia;
        _familiaActiva = string.Empty;
        RenderizarTodoDisenadorPos();
    }

    private async void OnAgregarFamiliaPosClicked(object? sender, EventArgs e)
    {
        var pagina = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
        if (string.IsNullOrWhiteSpace(_categoriaActiva))
        {
            await pagina.DisplayAlertAsync("Nueva Familia", "Selecciona primero una categoría para agregar la familia.", "Aceptar");
            return;
        }

        string? nombre = await pagina.DisplayPromptAsync(
            "Nueva Familia",
            $"Ingresa el nombre de la familia para '{_categoriaActiva}':",
            accept: "Crear",
            cancel: "Cancelar",
            placeholder: "Ej: Cervezas");

        if (string.IsNullOrWhiteSpace(nombre))
            return;

        string limpia = nombre.Trim();
        if (!_familiasManualesPorCat.TryGetValue(_categoriaActiva, out var set))
        {
            set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            _familiasManualesPorCat[_categoriaActiva] = set;
        }
        set.Add(limpia);

        if (!_ordenCustomFamilias.Contains(limpia, StringComparer.OrdinalIgnoreCase))
            _ordenCustomFamilias.Add(limpia);
        if (!_ordenFamilias.Contains(limpia, StringComparer.OrdinalIgnoreCase))
            _ordenFamilias.Add(limpia);

        _familiaActiva = limpia;
        RenderizarTodoDisenadorPos();
    }

    private void OnEditarCatFamPosClicked(object? sender, EventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(_familiaActiva))
            OnEditarFamiliaPosClicked(sender, e);
        else
            OnEditarCategoriaPosClicked(sender, e);
    }

    private void OnEliminarCatFamPosClicked(object? sender, EventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(_familiaActiva))
            OnEliminarFamiliaPosClicked(sender, e);
        else
            OnEliminarCategoriaPosClicked(sender, e);
    }

    private async void OnEditarCategoriaPosClicked(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_categoriaActiva))
            return;

        var pagina = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
        string? nuevoNombre = await pagina.DisplayPromptAsync(
            "Editar Categoría",
            $"Nuevo nombre para '{_categoriaActiva}':",
            accept: "Guardar",
            cancel: "Cancelar",
            initialValue: _categoriaActiva);

        if (string.IsNullOrWhiteSpace(nuevoNombre))
            return;

        string ant = _categoriaActiva;
        string nue = nuevoNombre.Trim();
        if (string.Equals(ant, nue, StringComparison.OrdinalIgnoreCase))
            return;

        try
        {
            var services = Application.Current?.Handler?.MauiContext?.Services
                ?? IPlatformApplication.Current?.Services;
            var scopeFactory = services?.GetService<IServiceScopeFactory>();
            if (scopeFactory is not null)
            {
                using var scope = scopeFactory.CreateScope();
                var cfgService = scope.ServiceProvider.GetRequiredService<ConfiguracionService>();
                await cfgService.RenombrarCategoriaAsync(ant, nue);
            }

            foreach (var p in _todosProductos.Where(x => x.PerteneceACategoria(ant)))
            {
                if (string.Equals(p.Categoria?.Trim(), ant, StringComparison.OrdinalIgnoreCase))
                    p.Categoria = nue;
                else
                {
                    var ex = p.ObtenerCategoriasTodas().Skip(1)
                        .Select(c => string.Equals(c, ant, StringComparison.OrdinalIgnoreCase) ? nue : c)
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToList();
                    p.CategoriasExtraJson = System.Text.Json.JsonSerializer.Serialize(ex);
                }
            }

            void ReemplazarEnLista(List<string> lista)
            {
                int idx = lista.FindIndex(c => string.Equals(c, ant, StringComparison.OrdinalIgnoreCase));
                if (idx >= 0) lista[idx] = nue;
            }
            ReemplazarEnLista(_ordenCustomCategorias);
            ReemplazarEnLista(_ordenCategorias);

            if (_coloresCategorias.TryGetValue(ant, out var col))
            {
                _coloresCategorias.Remove(ant);
                _coloresCategorias[nue] = col;
            }
            if (_ordenPorCategoria.TryGetValue(ant, out var ordIds))
            {
                _ordenPorCategoria.Remove(ant);
                _ordenPorCategoria[nue] = ordIds;
            }
            if (_familiasManualesPorCat.TryGetValue(ant, out var famsMan))
            {
                _familiasManualesPorCat.Remove(ant);
                _familiasManualesPorCat[nue] = famsMan;
            }

            _categoriaActiva = nue;
            RenderizarTodoDisenadorPos();
        }
        catch (Exception ex)
        {
            await pagina.DisplayAlertAsync("Categoría", $"No se pudo renombrar: {ex.Message}", "Aceptar");
        }
    }

    private async void OnEliminarCategoriaPosClicked(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_categoriaActiva))
            return;

        var pagina = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
        bool confirmar = await pagina.DisplayAlertAsync(
            "Eliminar Categoría",
            $"¿Seguro que deseas eliminar la categoría '{_categoriaActiva}'?\nLos productos que solo estaban aquí pasarán a 'Sin asignar'.",
            "Sí, eliminar",
            "Cancelar");

        if (!confirmar)
            return;

        string cat = _categoriaActiva;
        try
        {
            var services = Application.Current?.Handler?.MauiContext?.Services
                ?? IPlatformApplication.Current?.Services;
            var scopeFactory = services?.GetService<IServiceScopeFactory>();
            if (scopeFactory is not null)
            {
                using var scope = scopeFactory.CreateScope();
                var cfgService = scope.ServiceProvider.GetRequiredService<ConfiguracionService>();
                await cfgService.EliminarCategoriaAsync(cat);
            }

            foreach (var p in _todosProductos.Where(x => x.PerteneceACategoria(cat)))
                p.QuitarDeCategoria(cat);

            _ordenCustomCategorias.RemoveAll(c => string.Equals(c, cat, StringComparison.OrdinalIgnoreCase));
            _ordenCategorias.RemoveAll(c => string.Equals(c, cat, StringComparison.OrdinalIgnoreCase));
            _coloresCategorias.Remove(cat);
            _ordenPorCategoria.Remove(cat);
            _familiasManualesPorCat.Remove(cat);

            _categoriaActiva = _ordenCategorias.FirstOrDefault() ?? string.Empty;
            _familiaActiva = string.Empty;
            RenderizarTodoDisenadorPos();
        }
        catch (Exception ex)
        {
            await pagina.DisplayAlertAsync("Categoría", $"No se pudo eliminar: {ex.Message}", "Aceptar");
        }
    }

    private async void OnEditarFamiliaPosClicked(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_categoriaActiva) || string.IsNullOrWhiteSpace(_familiaActiva))
            return;

        var pagina = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
        string? nuevoNombre = await pagina.DisplayPromptAsync(
            "Editar Familia",
            $"Nuevo nombre para '{_familiaActiva}' en '{_categoriaActiva}':",
            accept: "Guardar",
            cancel: "Cancelar",
            initialValue: _familiaActiva);

        if (string.IsNullOrWhiteSpace(nuevoNombre))
            return;

        string ant = _familiaActiva;
        string nue = nuevoNombre.Trim();
        if (string.Equals(ant, nue, StringComparison.OrdinalIgnoreCase))
            return;

        try
        {
            var services = Application.Current?.Handler?.MauiContext?.Services
                ?? IPlatformApplication.Current?.Services;
            var scopeFactory = services?.GetService<IServiceScopeFactory>();
            if (scopeFactory is not null)
            {
                using var scope = scopeFactory.CreateScope();
                var cfgService = scope.ServiceProvider.GetRequiredService<ConfiguracionService>();
                await cfgService.RenombrarFamiliaEnCategoriaAsync(_categoriaActiva, ant, nue);
            }

            foreach (var p in _todosProductos)
            {
                if (p.PerteneceACategoria(_categoriaActiva) &&
                    string.Equals(p.ObtenerFamiliaEnCategoria(_categoriaActiva)?.Trim(), ant, StringComparison.OrdinalIgnoreCase))
                {
                    p.AsignarFamiliaEnCategoria(_categoriaActiva, nue);
                }
            }

            if (_familiasManualesPorCat.TryGetValue(_categoriaActiva, out var famsMan) && famsMan.Remove(ant))
                famsMan.Add(nue);

            if (!_ordenCustomFamilias.Contains(nue, StringComparer.OrdinalIgnoreCase))
                _ordenCustomFamilias.Add(nue);
            if (!_ordenFamilias.Contains(nue, StringComparer.OrdinalIgnoreCase))
                _ordenFamilias.Add(nue);

            _familiaActiva = nue;
            RenderizarTodoDisenadorPos();
        }
        catch (Exception ex)
        {
            await pagina.DisplayAlertAsync("Familia", $"No se pudo renombrar: {ex.Message}", "Aceptar");
        }
    }

    private async void OnEliminarFamiliaPosClicked(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_categoriaActiva) || string.IsNullOrWhiteSpace(_familiaActiva))
            return;

        var pagina = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
        bool confirmar = await pagina.DisplayAlertAsync(
            "Eliminar Familia",
            $"¿Seguro que deseas quitar la familia '{_familiaActiva}' de '{_categoriaActiva}'?\nLos productos pasarán a 'General' en esta categoría.",
            "Sí, eliminar",
            "Cancelar");

        if (!confirmar)
            return;

        string fam = _familiaActiva;
        try
        {
            var services = Application.Current?.Handler?.MauiContext?.Services
                ?? IPlatformApplication.Current?.Services;
            var scopeFactory = services?.GetService<IServiceScopeFactory>();
            if (scopeFactory is not null)
            {
                using var scope = scopeFactory.CreateScope();
                var cfgService = scope.ServiceProvider.GetRequiredService<ConfiguracionService>();
                await cfgService.EliminarFamiliaEnCategoriaAsync(_categoriaActiva, fam);
            }

            foreach (var p in _todosProductos)
            {
                if (p.PerteneceACategoria(_categoriaActiva) &&
                    string.Equals(p.ObtenerFamiliaEnCategoria(_categoriaActiva)?.Trim(), fam, StringComparison.OrdinalIgnoreCase))
                {
                    p.AsignarFamiliaEnCategoria(_categoriaActiva, "General");
                }
            }

            if (_familiasManualesPorCat.TryGetValue(_categoriaActiva, out var famsMan))
                famsMan.Remove(fam);

            _familiaActiva = string.Empty;
            RenderizarTodoDisenadorPos();
        }
        catch (Exception ex)
        {
            await pagina.DisplayAlertAsync("Familia", $"No se pudo eliminar: {ex.Message}", "Aceptar");
        }
    }

    private void LimpiarArrastre()
    {
        _categoriaArrastrada = null;
        _familiaArrastrada = null;
        _productoArrastrado = null;
    }

    private void OnCatSinAsignarClicked(object? sender, EventArgs e)
    {
        _verSinAsignar = true;
        ActualizarEstilosCatalogoTabs();
        RenderizarCatalogoDerecho();
    }

    private void OnCatTodosClicked(object? sender, EventArgs e)
    {
        _verSinAsignar = false;
        ActualizarEstilosCatalogoTabs();
        RenderizarCatalogoDerecho();
    }

    private void ActualizarEstilosCatalogoTabs()
    {
        AplicarEstiloTab(BtnCatSinAsignar, _verSinAsignar);
        AplicarEstiloTab(BtnCatTodos, !_verSinAsignar);
    }

    private void OnBuscarCatalogoPosChanged(object? sender, TextChangedEventArgs e)
    {
        RenderizarCatalogoDerecho();
    }

    private void AplicarModoOrdenEnVista(string modo)
    {
        if (modo == "Alfabetico")
        {
            _todosProductos = _todosProductos.OrderBy(p => p.Nombre, StringComparer.CurrentCultureIgnoreCase).ToList();
            _ordenCategorias = _ordenCategorias.OrderBy(c => c, StringComparer.CurrentCultureIgnoreCase).ToList();
            _ordenFamilias = _ordenFamilias.OrderBy(f => f, StringComparer.CurrentCultureIgnoreCase).ToList();
            return;
        }

        if (modo == "MasVendidos")
        {
            _todosProductos = _todosProductos
                .OrderByDescending(p => _conteoBoletas.GetValueOrDefault(p.ProductoID, 0))
                .ThenBy(p => p.Nombre, StringComparer.CurrentCultureIgnoreCase)
                .ToList();

            _ordenCategorias = _ordenCategorias
                .OrderByDescending(cat => _todosProductos
                    .Where(p => p.PerteneceACategoria(cat))
                    .Sum(p => _conteoBoletas.GetValueOrDefault(p.ProductoID, 0)))
                .ThenBy(c => c, StringComparer.CurrentCultureIgnoreCase)
                .ToList();

            _ordenFamilias = _ordenFamilias
                .OrderByDescending(fam => _todosProductos
                    .Where(p => string.Equals(p.Familia?.Trim(), fam, StringComparison.OrdinalIgnoreCase))
                    .Sum(p => _conteoBoletas.GetValueOrDefault(p.ProductoID, 0)))
                .ThenBy(f => f, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
            return;
        }

        // Modo Personalizado: restaurar el orden editable guardado en _ordenCustom*
        var idxProd = new Dictionary<int, int>(_ordenCustomProductosIds.Count);
        for (int i = 0; i < _ordenCustomProductosIds.Count; i++)
            idxProd.TryAdd(_ordenCustomProductosIds[i], i);

        _todosProductos = _todosProductos
            .OrderBy(p => idxProd.TryGetValue(p.ProductoID, out int pos) ? pos : int.MaxValue)
            .ThenBy(p => p.Nombre, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        var idxCat = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < _ordenCustomCategorias.Count; i++)
            idxCat.TryAdd(_ordenCustomCategorias[i], i);

        _ordenCategorias = _ordenCategorias
            .OrderBy(c => idxCat.TryGetValue(c, out int pos) ? pos : int.MaxValue)
            .ThenBy(c => c, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        var idxFam = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < _ordenCustomFamilias.Count; i++)
            idxFam.TryAdd(_ordenCustomFamilias[i], i);

        _ordenFamilias = _ordenFamilias
            .OrderBy(f => idxFam.TryGetValue(f, out int pos) ? pos : int.MaxValue)
            .ThenBy(f => f, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    private void SincronizarOrdenPersonalizadoDesdeVista()
    {
        _modoOrdenActual = "Personalizado";
        _ordenCustomProductosIds = _todosProductos.Select(p => p.ProductoID).ToList();
        _ordenCustomCategorias = [.. _ordenCategorias];
        _ordenCustomFamilias = [.. _ordenFamilias];
    }

    private async void OnGuardarOrdenClicked(object? sender, EventArgs e)
    {
        var pagina = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
        try
        {
            var services = Application.Current?.Handler?.MauiContext?.Services
                ?? IPlatformApplication.Current?.Services;
            var scopeFactory = services?.GetService<IServiceScopeFactory>();
            if (scopeFactory is null)
                return;

            using var scope = scopeFactory.CreateScope();
            var cfgService = scope.ServiceProvider.GetRequiredService<ConfiguracionService>();
            string coloresJson = System.Text.Json.JsonSerializer.Serialize(_coloresCategorias);
            string ordenPorCatJson = System.Text.Json.JsonSerializer.Serialize(_ordenPorCategoria);
            await cfgService.GuardarOrdenPosAsync(
                _ordenCustomProductosIds,
                _ordenCustomCategorias,
                _ordenCustomFamilias,
                SwMostrarGeneral.IsToggled,
                _asignacionesPendientes,
                _modoOrdenActual,
                coloresJson,
                ordenPorCatJson);

            _configActual.ModoOrdenPos = _modoOrdenActual;
            _configActual.ColoresCategoriasJson = coloresJson;
            _configActual.OrdenProductosPorCategoriaJson = ordenPorCatJson;
            _configActual.OrdenProductosJson = System.Text.Json.JsonSerializer.Serialize(_ordenCustomProductosIds);
            _configActual.OrdenCategoriasJson = System.Text.Json.JsonSerializer.Serialize(_ordenCustomCategorias);
            _configActual.OrdenFamiliasJson = System.Text.Json.JsonSerializer.Serialize(_ordenCustomFamilias);
            _asignacionesPendientes.Clear();

            string nombreModo = _modoOrdenActual switch
            {
                "Alfabetico" => "Ordenar A–Z",
                "MasVendidos" => "Más Vendidos (Boletas)",
                _ => "Personalizado"
            };
            await pagina.DisplayAlertAsync("Configuración", $"Orden guardado en modo '{nombreModo}'. Tu orden personalizado se mantiene respaldado.", "Aceptar");
        }
        catch (Exception ex)
        {
            await pagina.DisplayAlertAsync("Configuración", $"No se pudo guardar el orden: {ex.Message}", "Aceptar");
        }
    }

    private void CargarCamposEmpresaYParametros()
    {
        TxtNombreFantasia.Text = _configActual.NombreFantasia;
        TxtRazonSocial.Text = _configActual.RazonSocial;
        TxtRutEmpresa.Text = _configActual.RutEmpresa;
        TxtGiro.Text = _configActual.Giro;
        TxtDireccion.Text = _configActual.Direccion;
        TxtComuna.Text = _configActual.ComunaCiudad;
        TxtTelefono.Text = _configActual.Telefono;
        TxtEmail.Text = _configActual.EmailContacto;
        TxtMensajePie.Text = _configActual.MensajePieTicket;
        PkrAnchoTicket.SelectedIndex = _configActual.AnchoTicketMm == 58 ? 1 : 0;
        SwMostrarRutTicket.IsToggled = _configActual.MostrarRutEnTicket;
        SwImprimirAuto.IsToggled = _configActual.ImprimirAutomatico;

        TxtIva.Text = _configActual.PorcentajeIva.ToString();
        TxtHorasTurno.Text = _configActual.HorasTurnoPorDefecto.ToString();
        TxtStockUn.Text = _configActual.StockBajoUnidades.ToString();
        TxtStockGr.Text = _configActual.StockBajoGramos.ToString();
        SwVenderSinStock.IsToggled = _configActual.PermitirVenderSinStock;

        _tarifasDespacho = DespachoHelper.DeserializarTarifas(_configActual.TarifasDespachoJson);
        RenderizarComunasDespacho();
    }

    private void OnTabOrdenPosClicked(object? sender, EventArgs e)
    {
        _tabActual = TabConfig.OrdenPos;
        ActualizarEstilosTabs();
    }

    private void OnTabEmpresaClicked(object? sender, EventArgs e)
    {
        _tabActual = TabConfig.Empresa;
        ActualizarEstilosTabs();
    }

    private void OnTabParametrosClicked(object? sender, EventArgs e)
    {
        _tabActual = TabConfig.Parametros;
        ActualizarEstilosTabs();
    }

    private void OnTabDespachoClicked(object? sender, EventArgs e)
    {
        _tabActual = TabConfig.Despacho;
        ActualizarEstilosTabs();
    }

    private void ActualizarEstilosTabs()
    {
        PanelOrdenPos.IsVisible = _tabActual == TabConfig.OrdenPos;
        PanelEmpresa.IsVisible = _tabActual == TabConfig.Empresa;
        PanelParametros.IsVisible = _tabActual == TabConfig.Parametros;
        PanelDespacho.IsVisible = _tabActual == TabConfig.Despacho;

        AplicarEstiloTab(BtnTabOrdenPos, _tabActual == TabConfig.OrdenPos);
        AplicarEstiloTab(BtnTabEmpresa, _tabActual == TabConfig.Empresa);
        AplicarEstiloTab(BtnTabParametros, _tabActual == TabConfig.Parametros);
        AplicarEstiloTab(BtnTabDespacho, _tabActual == TabConfig.Despacho);
    }

    private static void AplicarEstiloTab(Button btn, bool activo)
    {
        if (activo)
        {
            btn.BackgroundColor = Color.FromArgb("#4F46E5");
            btn.TextColor = Colors.White;
        }
        else
        {
            btn.SetAppThemeColor(Button.BackgroundColorProperty, Color.FromArgb("#E2E8F0"), Color.FromArgb("#1E293B"));
            btn.SetAppThemeColor(Button.TextColorProperty, Color.FromArgb("#334155"), Color.FromArgb("#CBD5E1"));
        }
    }

    private void OnRutEmpresaChanged(object? sender, TextChangedEventArgs e)
    {
        if (_formateandoCampoEmpresa)
            return;

        _formateandoCampoEmpresa = true;
        try
        {
            TxtRutEmpresa.Text = RutHelper.FormatearEnVivo(e.NewTextValue);
            TxtRutEmpresa.CursorPosition = TxtRutEmpresa.Text?.Length ?? 0;
        }
        finally
        {
            _formateandoCampoEmpresa = false;
        }
    }

    private void OnTelefonoChanged(object? sender, TextChangedEventArgs e)
    {
        if (_formateandoCampoEmpresa)
            return;

        _formateandoCampoEmpresa = true;
        try
        {
            TxtTelefono.Text = RutHelper.FormatearTelefonoEnVivo(e.NewTextValue);
            TxtTelefono.CursorPosition = TxtTelefono.Text?.Length ?? 0;
        }
        finally
        {
            _formateandoCampoEmpresa = false;
        }
    }

    private async void OnGuardarEmpresaClicked(object? sender, EventArgs e)
    {
        var pagina = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
        try
        {
            string rut = TxtRutEmpresa.Text?.Trim() ?? string.Empty;
            if (!string.IsNullOrWhiteSpace(rut) && !RutHelper.EsValido(rut))
            {
                await pagina.DisplayAlertAsync("RUT Inválido", "El RUT de la empresa no es válido. Verifica el dígito verificador.", "Aceptar");
                return;
            }

            string email = TxtEmail.Text?.Trim() ?? string.Empty;
            if (!RutHelper.EsEmailValido(email))
            {
                await pagina.DisplayAlertAsync("Correo Inválido", "Ingresa un correo electrónico válido (ej: contacto@local.cl).", "Aceptar");
                return;
            }

            _configActual.NombreFantasia = TxtNombreFantasia.Text?.Trim() ?? string.Empty;
            _configActual.RazonSocial = TxtRazonSocial.Text?.Trim() ?? string.Empty;
            _configActual.RutEmpresa = rut;
            _configActual.Giro = TxtGiro.Text?.Trim() ?? string.Empty;
            _configActual.Direccion = TxtDireccion.Text?.Trim() ?? string.Empty;
            _configActual.ComunaCiudad = TxtComuna.Text?.Trim() ?? string.Empty;
            _configActual.Telefono = TxtTelefono.Text?.Trim() ?? string.Empty;
            _configActual.EmailContacto = email;
            _configActual.MensajePieTicket = TxtMensajePie.Text?.Trim() ?? string.Empty;
            _configActual.AnchoTicketMm = PkrAnchoTicket.SelectedIndex == 1 ? 58 : 80;
            _configActual.MostrarRutEnTicket = SwMostrarRutTicket.IsToggled;
            _configActual.ImprimirAutomatico = SwImprimirAuto.IsToggled;

            var services = Application.Current?.Handler?.MauiContext?.Services
                ?? IPlatformApplication.Current?.Services;
            var scopeFactory = services?.GetService<IServiceScopeFactory>();
            if (scopeFactory is null)
                return;

            using var scope = scopeFactory.CreateScope();
            var cfgService = scope.ServiceProvider.GetRequiredService<ConfiguracionService>();
            _configActual = await cfgService.GuardarConfiguracionAsync(_configActual);

            await pagina.DisplayAlertAsync("Configuración", "Datos de empresa y boleta guardados correctamente.", "Aceptar");
        }
        catch (Exception ex)
        {
            await pagina.DisplayAlertAsync("Configuración", $"Error al guardar: {ex.Message}", "Aceptar");
        }
    }

    private async void OnGuardarParametrosClicked(object? sender, EventArgs e)
    {
        var pagina = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
        try
        {
            if (int.TryParse(TxtIva.Text, out int iva))
                _configActual.PorcentajeIva = iva;
            if (int.TryParse(TxtHorasTurno.Text, out int hrs))
                _configActual.HorasTurnoPorDefecto = hrs;
            if (int.TryParse(TxtStockUn.Text, out int sun))
                _configActual.StockBajoUnidades = sun;
            if (int.TryParse(TxtStockGr.Text, out int sgr))
                _configActual.StockBajoGramos = sgr;

            _configActual.PermitirVenderSinStock = SwVenderSinStock.IsToggled;

            var services = Application.Current?.Handler?.MauiContext?.Services
                ?? IPlatformApplication.Current?.Services;
            var scopeFactory = services?.GetService<IServiceScopeFactory>();
            if (scopeFactory is null)
                return;

            using var scope = scopeFactory.CreateScope();
            var cfgService = scope.ServiceProvider.GetRequiredService<ConfiguracionService>();
            _configActual = await cfgService.GuardarConfiguracionAsync(_configActual);

            await pagina.DisplayAlertAsync("Configuración", "Parámetros del POS guardados correctamente.", "Aceptar");
        }
        catch (Exception ex)
        {
            await pagina.DisplayAlertAsync("Configuración", $"Error al guardar parámetros: {ex.Message}", "Aceptar");
        }
    }

    private void RenderizarComunasDespacho()
    {
        bool oscuro = Application.Current?.RequestedTheme == AppTheme.Dark;
        ContenedorComunasDespacho.Children.Clear();

        if (_tarifasDespacho.Count == 0)
        {
            ContenedorComunasDespacho.Children.Add(new Label
            {
                Text = "Aún no hay comunas configuradas. Agrega tu primera comuna arriba (costo 0 = despacho gratis).",
                FontSize = 12.5,
                TextColor = Color.FromArgb(oscuro ? "#94A3B8" : "#64748B")
            });
            return;
        }

        foreach (var t in _tarifasDespacho)
        {
            var card = new Border
            {
                Padding = new Thickness(12, 8),
                StrokeThickness = 1,
                StrokeShape = new RoundRectangle { CornerRadius = 10 },
                BackgroundColor = Color.FromArgb(oscuro ? "#1E293B" : "#F8FAFC"),
                Stroke = Color.FromArgb(oscuro ? "#334155" : "#E2E8F0")
            };

            var grid = new Grid
            {
                ColumnDefinitions =
                [
                    new ColumnDefinition(new GridLength(1.6, GridUnitType.Star)),
                    new ColumnDefinition(new GridLength(145, GridUnitType.Absolute)),
                    new ColumnDefinition(new GridLength(60, GridUnitType.Absolute)),
                    new ColumnDefinition(new GridLength(38, GridUnitType.Absolute))
                ],
                ColumnSpacing = 12
            };

            var lblComuna = new Label
            {
                Text = t.Comuna,
                FontSize = 13,
                FontAttributes = FontAttributes.Bold,
                VerticalOptions = LayoutOptions.Center,
                TextColor = Color.FromArgb(oscuro ? "#F1F5F9" : "#0F172A")
            };

            var txtCosto = new Entry
            {
                Text = t.Costo > 0 ? MonedaHelper.Formatear(t.Costo, conSigno: false) : "0",
                Placeholder = "0 (Gratis)",
                Keyboard = Keyboard.Numeric,
                FontSize = 12.5,
                FontAttributes = FontAttributes.Bold,
                HorizontalTextAlignment = TextAlignment.End,
                BackgroundColor = Color.FromArgb(oscuro ? "#0F172A" : "#FFFFFF"),
                TextColor = t.Costo == 0 ? Color.FromArgb("#10B981") : Color.FromArgb(oscuro ? "#F1F5F9" : "#0F172A")
            };
            var tarifaRef = t;
            bool formateandoCosto = false;
            txtCosto.TextChanged += (_, e) =>
            {
                if (formateandoCosto)
                    return;

                formateandoCosto = true;
                try
                {
                    int val = Math.Max(0, MonedaHelper.LimpiarEntero(e.NewTextValue));
                    tarifaRef.Costo = val;
                    txtCosto.TextColor = val == 0 ? Color.FromArgb("#10B981") : Color.FromArgb(oscuro ? "#F1F5F9" : "#0F172A");

                    if (!string.IsNullOrWhiteSpace(e.NewTextValue))
                    {
                        string fmt = MonedaHelper.Formatear(val, conSigno: false);
                        if (txtCosto.Text != fmt)
                        {
                            txtCosto.Text = fmt;
                            txtCosto.Dispatcher.Dispatch(() =>
                            {
                                txtCosto.CursorPosition = fmt.Length;
                                txtCosto.SelectionLength = 0;
                            });
                        }
                    }
                }
                finally
                {
                    formateandoCosto = false;
                }
            };

            var swHab = new Switch
            {
                IsToggled = t.Habilitada,
                OnColor = Color.FromArgb("#10B981"),
                VerticalOptions = LayoutOptions.Center,
                HorizontalOptions = LayoutOptions.Center
            };
            swHab.Toggled += (_, e) => tarifaRef.Habilitada = e.Value;

            var btnDel = new Button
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
            btnDel.Clicked += (_, _) =>
            {
                _tarifasDespacho.Remove(tarifaRef);
                RenderizarComunasDespacho();
            };

            grid.Add(lblComuna, 0, 0);
            grid.Add(txtCosto, 1, 0);
            grid.Add(swHab, 2, 0);
            grid.Add(btnDel, 3, 0);

            card.Content = grid;
            ContenedorComunasDespacho.Children.Add(card);
        }
    }

    private bool _formateandoCostoComuna;

    private void OnCostoNuevaComunaChanged(object? sender, TextChangedEventArgs e)
    {
        if (_formateandoCostoComuna || sender is not Entry entry || string.IsNullOrWhiteSpace(e.NewTextValue))
            return;

        _formateandoCostoComuna = true;
        try
        {
            int val = MonedaHelper.LimpiarEntero(e.NewTextValue);
            string fmt = MonedaHelper.Formatear(val, conSigno: false);
            if (entry.Text != fmt)
            {
                entry.Text = fmt;
                entry.Dispatcher.Dispatch(() =>
                {
                    entry.CursorPosition = fmt.Length;
                    entry.SelectionLength = 0;
                });
            }
        }
        finally
        {
            _formateandoCostoComuna = false;
        }
    }

    private void OnAgregarComunaClicked(object? sender, EventArgs e)
    {
        string comuna = (TxtNuevaComuna.Text ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(comuna))
            return;

        int costo = Math.Max(0, MonedaHelper.LimpiarEntero(TxtCostoNuevaComuna.Text));
        var existente = _tarifasDespacho.FirstOrDefault(t => string.Equals(t.Comuna, comuna, StringComparison.OrdinalIgnoreCase));
        if (existente is not null)
        {
            existente.Costo = costo;
            existente.Habilitada = true;
        }
        else
        {
            _tarifasDespacho.Add(new TarifaDespachoComuna
            {
                Comuna = comuna,
                Costo = costo,
                Habilitada = true
            });
            _tarifasDespacho = _tarifasDespacho.OrderBy(t => t.Comuna).ToList();
        }

        TxtNuevaComuna.Text = string.Empty;
        TxtCostoNuevaComuna.Text = string.Empty;
        RenderizarComunasDespacho();
    }

    private async void OnGuardarDespachoClicked(object? sender, EventArgs e)
    {
        var pagina = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
        try
        {
            _configActual.TarifasDespachoJson = DespachoHelper.SerializarTarifas(_tarifasDespacho);

            var services = Application.Current?.Handler?.MauiContext?.Services
                ?? IPlatformApplication.Current?.Services;
            var scopeFactory = services?.GetService<IServiceScopeFactory>();
            if (scopeFactory is null)
                return;

            using var scope = scopeFactory.CreateScope();
            var cfgService = scope.ServiceProvider.GetRequiredService<ConfiguracionService>();
            _configActual = await cfgService.GuardarConfiguracionAsync(_configActual);

            await pagina.DisplayAlertAsync("Configuración", "Tarifas de despacho por comuna guardadas correctamente.", "Aceptar");
        }
        catch (Exception ex)
        {
            await pagina.DisplayAlertAsync("Configuración", $"Error al guardar tarifas de despacho: {ex.Message}", "Aceptar");
        }
    }
}
