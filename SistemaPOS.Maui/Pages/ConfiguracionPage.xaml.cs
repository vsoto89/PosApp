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
    private enum TabConfig { OrdenPos, Empresa, Parametros }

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
    private readonly Dictionary<int, (string Categoria, string Familia)> _asignacionesPendientes = [];

    private string _categoriaActiva = string.Empty;
    private string _familiaActiva = string.Empty;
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
                .Select(p => p.Categoria?.Trim() ?? string.Empty)
                .Where(c => !string.IsNullOrWhiteSpace(c)
                         && !string.Equals(c, "General", StringComparison.OrdinalIgnoreCase)
                         && !string.Equals(c, "Sin asignar", StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(c => c)
                .ToList();
            _ordenCustomCategorias = ConfiguracionService.AplicarOrdenStrings(cats, _configActual.OrdenCategoriasJson);

            var fams = productosCustom
                .Select(p => p.Familia?.Trim() ?? string.Empty)
                .Where(f => !string.IsNullOrWhiteSpace(f)
                         && !string.Equals(f, "Todas", StringComparison.OrdinalIgnoreCase)
                         && !string.Equals(f, "General", StringComparison.OrdinalIgnoreCase)
                         && !string.Equals(f, "Sin asignar", StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(f => f)
                .ToList();
            _ordenCustomFamilias = ConfiguracionService.AplicarOrdenStrings(fams, _configActual.OrdenFamiliasJson);

            _todosProductos = [.. productosCustom];
            _ordenCategorias = [.. _ordenCustomCategorias];
            _ordenFamilias = [.. _ordenCustomFamilias];

            _modoOrdenActual = ConfiguracionService.NormalizarModoOrden(_configActual.ModoOrdenPos);
            AplicarModoOrdenEnVista(_modoOrdenActual);

            if (string.IsNullOrWhiteSpace(_categoriaActiva) || !_ordenCategorias.Contains(_categoriaActiva, StringComparer.OrdinalIgnoreCase))
                _categoriaActiva = _ordenCategorias.FirstOrDefault() ?? string.Empty;

            SwMostrarGeneral.IsToggled = _configActual.MostrarGeneralYTodasPos;
            _asignacionesPendientes.Clear();

            CargarCamposEmpresaYParametros();
            ActualizarEstilosModoOrden();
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

    private void RenderizarCategoriasPos()
    {
        FlexCategoriasPos.Children.Clear();

        foreach (string cat in _ordenCategorias)
        {
            bool activa = string.Equals(cat, _categoriaActiva, StringComparison.OrdinalIgnoreCase);

            var border = new Border
            {
                Padding = new Thickness(12, 6),
                Margin = new Thickness(0, 0, 8, 6),
                StrokeShape = new RoundRectangle { CornerRadius = 16 },
                StrokeThickness = 1,
                BackgroundColor = activa ? Color.FromArgb("#7C3AED") : Colors.Transparent
            };

            if (!activa)
            {
                border.SetAppThemeColor(Border.BackgroundColorProperty, Color.FromArgb("#F1F5F9"), Color.FromArgb("#1E293B"));
                border.SetAppThemeColor(Border.StrokeProperty, Color.FromArgb("#CBD5E1"), Color.FromArgb("#334155"));
            }
            else
            {
                border.Stroke = Color.FromArgb("#7C3AED");
            }

            var lbl = new Label
            {
                Text = cat,
                FontSize = 12,
                FontAttributes = FontAttributes.Bold,
                InputTransparent = true,
                TextColor = activa ? Colors.White : Color.FromArgb("#334155")
            };
            if (!activa)
                lbl.SetAppThemeColor(Label.TextColorProperty, Color.FromArgb("#334155"), Color.FromArgb("#E2E8F0"));

            border.Content = lbl;

            var tap = new TapGestureRecognizer();
            tap.Tapped += (_, _) =>
            {
                _categoriaActiva = cat;
                _familiaActiva = string.Empty;
                RenderizarTodoDisenadorPos();
            };
            border.GestureRecognizers.Add(tap);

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
            .Where(p => string.Equals(p.Categoria?.Trim(), _categoriaActiva, StringComparison.OrdinalIgnoreCase))
            .Select(p => p.Familia?.Trim() ?? string.Empty)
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
            tap.Tapped += (_, _) =>
            {
                _familiaActiva = string.Equals(_familiaActiva, fam, StringComparison.OrdinalIgnoreCase)
                    ? string.Empty
                    : fam;
                RenderizarTodoDisenadorPos();
            };
            border.GestureRecognizers.Add(tap);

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
        return _todosProductos.Where(p =>
        {
            if (string.Equals(p.Categoria, "Sin asignar", StringComparison.OrdinalIgnoreCase))
                return false;

            if (!string.IsNullOrWhiteSpace(_categoriaActiva) &&
                !string.Equals(p.Categoria?.Trim(), _categoriaActiva, StringComparison.OrdinalIgnoreCase))
                return false;

            if (!string.IsNullOrWhiteSpace(_familiaActiva) &&
                !string.Equals(p.Familia?.Trim(), _familiaActiva, StringComparison.OrdinalIgnoreCase))
                return false;

            return true;
        }).ToList();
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
        if (!string.Equals(origen.Categoria?.Trim(), destino.Categoria?.Trim(), StringComparison.OrdinalIgnoreCase) ||
            (!string.IsNullOrWhiteSpace(_familiaActiva) && !string.Equals(origen.Familia?.Trim(), _familiaActiva, StringComparison.OrdinalIgnoreCase)))
        {
            origen.Categoria = destino.Categoria;
            origen.Familia = string.IsNullOrWhiteSpace(_familiaActiva) ? destino.Familia : _familiaActiva;
            _asignacionesPendientes[origen.ProductoID] = (origen.Categoria, origen.Familia);
        }

        int idxO = _todosProductos.IndexOf(origen);
        int idxD = _todosProductos.IndexOf(destino);
        if (idxO >= 0 && idxD >= 0)
        {
            _todosProductos.RemoveAt(idxO);
            _todosProductos.Insert(idxD, origen);
            SincronizarOrdenPersonalizadoDesdeVista();
        }

        RenderizarTodoDisenadorPos();
    }

    private void AsignarProductoACategoria(Producto prod, string categoria, string familia)
    {
        prod.Categoria = categoria;
        if (!string.IsNullOrWhiteSpace(familia))
            prod.Familia = familia;
        else if (string.IsNullOrWhiteSpace(prod.Familia) || string.Equals(prod.Familia, "Sin asignar", StringComparison.OrdinalIgnoreCase))
            prod.Familia = "General";

        _asignacionesPendientes[prod.ProductoID] = (prod.Categoria, prod.Familia);
        RenderizarTodoDisenadorPos();
    }

    private void QuitarProductoDeCategoria(Producto prod)
    {
        prod.Categoria = "Sin asignar";
        prod.Familia = "Sin asignar";
        _asignacionesPendientes[prod.ProductoID] = ("Sin asignar", "Sin asignar");
        RenderizarTodoDisenadorPos();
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

    private void OnOrdenarPersonalizadoClicked(object? sender, EventArgs e)
    {
        _modoOrdenActual = "Personalizado";
        AplicarModoOrdenEnVista(_modoOrdenActual);
        ActualizarEstilosModoOrden();
        RenderizarTodoDisenadorPos();
    }

    private void OnOrdenarAlfabeticoClicked(object? sender, EventArgs e)
    {
        _modoOrdenActual = "Alfabetico";
        AplicarModoOrdenEnVista(_modoOrdenActual);
        ActualizarEstilosModoOrden();
        RenderizarTodoDisenadorPos();
    }

    private void OnOrdenarMasVendidosClicked(object? sender, EventArgs e)
    {
        _modoOrdenActual = "MasVendidos";
        AplicarModoOrdenEnVista(_modoOrdenActual);
        ActualizarEstilosModoOrden();
        RenderizarTodoDisenadorPos();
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
                    .Where(p => string.Equals(p.Categoria?.Trim(), cat, StringComparison.OrdinalIgnoreCase))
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
        ActualizarEstilosModoOrden();
    }

    private void ActualizarEstilosModoOrden()
    {
        bool oscuro = Application.Current?.RequestedTheme == AppTheme.Dark;
        Color inactivoBg = Color.FromArgb(oscuro ? "#1E293B" : "#E2E8F0");
        Color inactivoText = Color.FromArgb(oscuro ? "#CBD5E1" : "#334155");

        BtnModoPersonalizado.BackgroundColor = _modoOrdenActual == "Personalizado" ? Color.FromArgb("#2563EB") : inactivoBg;
        BtnModoPersonalizado.TextColor = _modoOrdenActual == "Personalizado" ? Colors.White : inactivoText;

        BtnModoAlfabetico.BackgroundColor = _modoOrdenActual == "Alfabetico" ? Color.FromArgb("#2563EB") : inactivoBg;
        BtnModoAlfabetico.TextColor = _modoOrdenActual == "Alfabetico" ? Colors.White : inactivoText;

        BtnModoMasVendidos.BackgroundColor = _modoOrdenActual == "MasVendidos" ? Color.FromArgb("#D97706") : inactivoBg;
        BtnModoMasVendidos.TextColor = _modoOrdenActual == "MasVendidos" ? Colors.White : inactivoText;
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
            await cfgService.GuardarOrdenPosAsync(
                _ordenCustomProductosIds,
                _ordenCustomCategorias,
                _ordenCustomFamilias,
                SwMostrarGeneral.IsToggled,
                _asignacionesPendientes,
                _modoOrdenActual);

            _configActual.ModoOrdenPos = _modoOrdenActual;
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

    private void ActualizarEstilosTabs()
    {
        PanelOrdenPos.IsVisible = _tabActual == TabConfig.OrdenPos;
        PanelEmpresa.IsVisible = _tabActual == TabConfig.Empresa;
        PanelParametros.IsVisible = _tabActual == TabConfig.Parametros;

        AplicarEstiloTab(BtnTabOrdenPos, _tabActual == TabConfig.OrdenPos);
        AplicarEstiloTab(BtnTabEmpresa, _tabActual == TabConfig.Empresa);
        AplicarEstiloTab(BtnTabParametros, _tabActual == TabConfig.Parametros);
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
}
