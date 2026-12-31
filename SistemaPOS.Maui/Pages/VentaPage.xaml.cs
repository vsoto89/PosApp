using Microsoft.Maui.Controls.Shapes;
using SistemaPOS.Core.Helpers;
using SistemaPOS.Core.Models;
using SistemaPOS.Core.Services;
using SistemaPOS.Maui.Helpers;
using SistemaPOS.Maui.Modals;

namespace SistemaPOS.Maui.Pages;

public partial class VentaPage : ContentPage
{
    private readonly Usuario? _usuarioActual;
    private readonly IServiceProvider? _services;

    private string _categoriaActiva = "General";
    private string _subFamiliaActiva = "Todas";
    private bool _cargandoCatalogo;

    private List<string> _categorias = ["General"];
    private List<string> _subFamilias = ["Todas"];
    private List<Producto> _productos = [];
    private readonly Dictionary<int, Producto> _cacheProductos = new();
    private ConfiguracionPos? _configPos;
    private string? _modoOrdenOverride;
    private readonly List<CarritoItem> _carrito = [];
    private int? _ventaEnEsperaId;
    private Cliente? _clienteSeleccionado;
    private bool _procesandoTicket;
    private bool _procesandoReserva;

    public VentaPage(Usuario? usuario = null)
    {
        _usuarioActual = usuario;
        _services = Application.Current?.Handler?.MauiContext?.Services
            ?? IPlatformApplication.Current?.Services;

        InitializeComponent();

        if (Application.Current is not null)
        {
            Application.Current.RequestedThemeChanged += (_, _) =>
            {
                RenderizarCategorias();
                RenderizarSubFamilias();
                RenderizarProductos();
                ActualizarCarritoUI();
            };
        }

        CargarVendedores();
        RenderizarCategorias();
        RenderizarProductos();
        ActualizarCarritoUI();
    }

    public async Task CargarCatalogoAsync()
    {
        if (_cargandoCatalogo)
            return;

        if (_services is null)
        {
            await DisplayAlertAsync("Error", "No se pudo resolver el contenedor de servicios.", "Aceptar");
            return;
        }

        _cargandoCatalogo = true;
        try
        {
            using var scope = _services.CreateScope();
            var productoService = scope.ServiceProvider.GetRequiredService<ProductoService>();
            var configService = scope.ServiceProvider.GetRequiredService<ConfiguracionService>();
            var config = await configService.ObtenerConfiguracionAsync();
            if (!string.IsNullOrWhiteSpace(_modoOrdenOverride))
                config.ModoOrdenPos = _modoOrdenOverride;

            _configPos = config;
            string modoOrden = ConfiguracionService.NormalizarModoOrden(config.ModoOrdenPos);
            ActualizarEstilosModoOrdenRapido(modoOrden);
            Dictionary<int, int>? conteoBoletas = null;
            List<Producto>? todosParaConteo = null;
            if (modoOrden == "MasVendidos")
            {
                conteoBoletas = await configService.ObtenerConteoBoletasPorProductoAsync();
                todosParaConteo = await productoService.ObtenerProductosActivosAsync();
            }

            var categoriasDb = await productoService.ObtenerCategoriasAsync();
            var catsOrdenadas = ConfiguracionService.AplicarOrdenCategoriasPorModo(
                categoriasDb.Where(c => !string.Equals(c, "General", StringComparison.OrdinalIgnoreCase)
                                     && !string.Equals(c, "Sin asignar", StringComparison.OrdinalIgnoreCase)).ToList(),
                config,
                todosParaConteo,
                conteoBoletas);

            _categorias = config.MostrarGeneralYTodasPos
                ? ["General", .. catsOrdenadas]
                : catsOrdenadas;

            if (_categorias.Count == 0)
            {
                _categoriaActiva = string.Empty;
            }
            else if (!_categorias.Contains(_categoriaActiva, StringComparer.OrdinalIgnoreCase))
            {
                _categoriaActiva = _categorias[0];
            }

            var familiasDb = await productoService.ObtenerFamiliasPorCategoriaAsync(
                string.IsNullOrWhiteSpace(_categoriaActiva) || string.Equals(_categoriaActiva, "General", StringComparison.OrdinalIgnoreCase)
                    ? null
                    : _categoriaActiva);

            var famsOrdenadas = ConfiguracionService.AplicarOrdenFamiliasPorModo(
                familiasDb.Where(f => !string.Equals(f, "Todas", StringComparison.OrdinalIgnoreCase)).ToList(),
                config,
                todosParaConteo,
                conteoBoletas);

            _subFamilias = config.MostrarGeneralYTodasPos
                ? ["Todas", .. famsOrdenadas]
                : famsOrdenadas;

            if (config.MostrarGeneralYTodasPos)
            {
                if (!_subFamilias.Contains(_subFamiliaActiva, StringComparer.OrdinalIgnoreCase))
                    _subFamiliaActiva = "Todas";
            }
            else
            {
                if (!_subFamilias.Contains(_subFamiliaActiva, StringComparer.OrdinalIgnoreCase))
                    _subFamiliaActiva = string.Empty;
            }

            string filtro = (TxtBuscarProducto.Text ?? string.Empty).Trim();
            bool hayBusqueda = !string.IsNullOrWhiteSpace(filtro);

            var productosDb = await productoService.ObtenerProductosActivosAsync(
                filtro: hayBusqueda ? filtro : null,
                categoria: hayBusqueda ? null : (string.IsNullOrWhiteSpace(_categoriaActiva) ? null : _categoriaActiva),
                familia: hayBusqueda ? null : (string.IsNullOrWhiteSpace(_subFamiliaActiva) ? null : _subFamiliaActiva));

            _productos = ConfiguracionService.AplicarOrdenProductosPorModo(productosDb, config, conteoBoletas, _categoriaActiva);

            CargarVendedores();
            RenderizarCategorias();
            RenderizarSubFamilias();
            RenderizarProductos();
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Error de Base de Datos", $"No se pudieron cargar los productos:\n{ex.Message}", "Aceptar");
        }
        finally
        {
            _cargandoCatalogo = false;
        }
    }

    private void ActualizarEstilosModoOrdenRapido(string modoOrden)
    {
        bool oscuro = Application.Current?.RequestedTheme == AppTheme.Dark;
        Color inactivoBg = Color.FromArgb(oscuro ? "#1E293B" : "#E2E8F0");
        Color inactivoTxt = Color.FromArgb(oscuro ? "#CBD5E1" : "#334155");

        BtnOrdenPersonalizado.BackgroundColor = modoOrden == "Personalizado" ? Color.FromArgb("#2563EB") : inactivoBg;
        BtnOrdenPersonalizado.TextColor = modoOrden == "Personalizado" ? Colors.White : inactivoTxt;

        BtnOrdenAlfabetico.BackgroundColor = modoOrden == "Alfabetico" ? Color.FromArgb("#2563EB") : inactivoBg;
        BtnOrdenAlfabetico.TextColor = modoOrden == "Alfabetico" ? Colors.White : inactivoTxt;

        BtnOrdenMasVendidos.BackgroundColor = modoOrden == "MasVendidos" ? Color.FromArgb("#D97706") : inactivoBg;
        BtnOrdenMasVendidos.TextColor = modoOrden == "MasVendidos" ? Colors.White : inactivoTxt;
    }

    private async void OnOrdenPersonalizadoClicked(object? sender, EventArgs e)
    {
        _modoOrdenOverride = "Personalizado";
        await CargarCatalogoAsync();
    }

    private async void OnOrdenAlfabeticoClicked(object? sender, EventArgs e)
    {
        _modoOrdenOverride = "Alfabetico";
        await CargarCatalogoAsync();
    }

    private async void OnOrdenMasVendidosClicked(object? sender, EventArgs e)
    {
        _modoOrdenOverride = "MasVendidos";
        await CargarCatalogoAsync();
    }

    private void CargarVendedores()
    {
        string? seleccionPrevia = PkrVendedor.SelectedItem?.ToString();
        var vendedores = new List<string>();
        var vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AgregarSiNoExiste(string? nombre)
        {
            if (string.IsNullOrWhiteSpace(nombre))
                return;

            string limpio = nombre.Trim();
            if (vistos.Add(limpio))
                vendedores.Add(limpio);
        }

        string? actual = !string.IsNullOrWhiteSpace(_usuarioActual?.NombreCompleto)
            ? _usuarioActual.NombreCompleto
            : _usuarioActual?.NombreUsuario;
        AgregarSiNoExiste(actual);

        if (_services is not null)
        {
            try
            {
                using var scope = _services.CreateScope();
                var usuarioService = scope.ServiceProvider.GetRequiredService<UsuarioService>();
                var activos = usuarioService.ObtenerUsuarios(estado: "Activos");

                foreach (var u in activos)
                {
                    if (string.Equals(u.Rol?.Trim(), "Vendedor", StringComparison.OrdinalIgnoreCase))
                    {
                        string nombre = !string.IsNullOrWhiteSpace(u.NombreCompleto)
                            ? u.NombreCompleto
                            : u.NombreUsuario;
                        AgregarSiNoExiste(nombre);
                    }
                }
            }
            catch
            {
                // Mantener al menos el usuario en sesión si falla la consulta
            }
        }

        if (vendedores.Count == 0)
            vendedores.Add("Caja");

        PkrVendedor.ItemsSource = vendedores;

        int idx = !string.IsNullOrWhiteSpace(seleccionPrevia)
            ? vendedores.FindIndex(v => string.Equals(v, seleccionPrevia, StringComparison.OrdinalIgnoreCase))
            : -1;
        PkrVendedor.SelectedIndex = idx >= 0 ? idx : 0;
    }

    private void RenderizarCategorias()
    {
        FlexCategorias.Children.Clear();

        var colores = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!string.IsNullOrWhiteSpace(_configPos?.ColoresCategoriasJson))
        {
            try
            {
                var dict = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(_configPos.ColoresCategoriasJson);
                if (dict is not null)
                {
                    foreach (var kv in dict)
                        colores[kv.Key] = kv.Value;
                }
            }
            catch { }
        }

        foreach (var cat in _categorias)
        {
            bool activa = string.Equals(cat, _categoriaActiva, StringComparison.OrdinalIgnoreCase);
            bool tieneColorCustom = colores.TryGetValue(cat, out var customHex) && !string.IsNullOrWhiteSpace(customHex);

            var btn = new Button
            {
                Text = cat,
                BorderWidth = 1,
                FontAttributes = FontAttributes.Bold,
                FontSize = 12,
                MinimumHeightRequest = 36,
                Padding = new Thickness(14, 6),
                CornerRadius = 16,
                Margin = new Thickness(0, 0, 8, 8)
            };

            if (tieneColorCustom)
            {
                var colorCat = Color.FromArgb(customHex!);
                if (activa)
                {
                    btn.BackgroundColor = colorCat;
                    btn.TextColor = Colors.White;
                    btn.BorderColor = colorCat;
                }
                else
                {
                    btn.BackgroundColor = colorCat.WithAlpha(0.14f);
                    btn.TextColor = colorCat;
                    btn.BorderColor = colorCat.WithAlpha(0.45f);
                }
            }
            else if (activa)
            {
                btn.BackgroundColor = Color.FromArgb("#7C3AED");
                btn.TextColor = Colors.White;
                btn.BorderColor = Color.FromArgb("#7C3AED");
            }
            else
            {
                btn.SetAppThemeColor(Button.BackgroundColorProperty, Color.FromArgb("#EDE9FE"), Color.FromArgb("#2E1065"));
                btn.SetAppThemeColor(Button.TextColorProperty, Color.FromArgb("#5B21B6"), Color.FromArgb("#C4B5FD"));
                btn.SetAppThemeColor(Button.BorderColorProperty, Color.FromArgb("#DDD6FE"), Color.FromArgb("#5B21B6"));
            }

            btn.Clicked += async (_, _) =>
            {
                _categoriaActiva = cat;
                _subFamiliaActiva = _subFamilias.Contains("Todas", StringComparer.OrdinalIgnoreCase) ? "Todas" : string.Empty;
                await CargarCatalogoAsync();
            };

            FlexCategorias.Children.Add(btn);
        }
    }

    private void RenderizarSubFamilias()
    {
        FlexSubFamilias.Children.Clear();

        if (_subFamilias.Count <= 1)
        {
            FlexSubFamilias.IsVisible = false;
            return;
        }

        FlexSubFamilias.IsVisible = true;
        foreach (var fam in _subFamilias)
        {
            bool activa = string.Equals(fam, _subFamiliaActiva, StringComparison.OrdinalIgnoreCase);
            var btn = new Button
            {
                Text = fam,
                FontAttributes = FontAttributes.Bold,
                FontSize = 11,
                MinimumHeightRequest = 32,
                Padding = new Thickness(12, 5),
                CornerRadius = 14,
                Margin = new Thickness(0, 0, 8, 6)
            };

            if (activa)
            {
                btn.SetAppThemeColor(Button.BackgroundColorProperty, Color.FromArgb("#1E293B"), Color.FromArgb("#2563EB"));
                btn.TextColor = Colors.White;
            }
            else
            {
                btn.SetAppThemeColor(Button.BackgroundColorProperty, Color.FromArgb("#E2E8F0"), Color.FromArgb("#273549"));
                btn.SetAppThemeColor(Button.TextColorProperty, Color.FromArgb("#334155"), Color.FromArgb("#F1F5F9"));
            }

            btn.Clicked += async (_, _) =>
            {
                if (!string.Equals(fam, "Todas", StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(_subFamiliaActiva, fam, StringComparison.OrdinalIgnoreCase) &&
                    !_subFamilias.Contains("Todas", StringComparer.OrdinalIgnoreCase))
                {
                    _subFamiliaActiva = string.Empty;
                }
                else
                {
                    _subFamiliaActiva = fam;
                }
                await CargarCatalogoAsync();
            };

            FlexSubFamilias.Children.Add(btn);
        }
    }

    private Border CrearTarjetaProducto(Producto prod)
    {
        var tarjeta = new Border
        {
            WidthRequest = 168,
            MinimumHeightRequest = 232,
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = 14 },
            Padding = new Thickness(10, 10, 10, 12),
            Margin = new Thickness(0, 0, 12, 12)
        };
        tarjeta.SetAppThemeColor(Border.BackgroundColorProperty, Colors.White, Color.FromArgb("#273549"));
        tarjeta.SetAppThemeColor(Border.StrokeProperty, Color.FromArgb("#E2E8F0"), Color.FromArgb("#334155"));

        var stack = new VerticalStackLayout { Spacing = 3 };

        var imagenSource = ImagenProductoHelper.CrearImageSource(prod.ImagenArchivo, maxDimensionPx: 200);

        View vistaVisualProducto;
        if (imagenSource is not null)
        {
            vistaVisualProducto = new Border
            {
                HeightRequest = 100,
                StrokeThickness = 0,
                StrokeShape = new RoundRectangle { CornerRadius = 10 },
                BackgroundColor = Colors.White,
                Padding = new Thickness(6),
                HorizontalOptions = LayoutOptions.Fill,
                Content = new Image
                {
                    Source = imagenSource,
                    Aspect = Aspect.AspectFit,
                    HorizontalOptions = LayoutOptions.Fill,
                    VerticalOptions = LayoutOptions.Fill
                }
            };
        }
        else
        {
            var iconLabel = new Label
            {
                Text = prod.EsPesable ? IconosPos.Balanza : IconosPos.Paquete,
                FontFamily = "MaterialIcons",
                FontSize = 36,
                HorizontalOptions = LayoutOptions.Center,
                HeightRequest = 100,
                VerticalTextAlignment = TextAlignment.Center
            };
            iconLabel.SetAppThemeColor(Label.TextColorProperty, Color.FromArgb("#2563EB"), Color.FromArgb("#60A5FA"));
            vistaVisualProducto = iconLabel;
        }

        var lblNombre = new Label
        {
            Text = string.IsNullOrWhiteSpace(prod.NombreCorto) ? prod.Nombre : prod.NombreCorto,
            FontSize = 12,
            FontAttributes = FontAttributes.Bold,
            HorizontalTextAlignment = TextAlignment.Center,
            LineBreakMode = LineBreakMode.TailTruncation,
            MaxLines = 1,
            Margin = new Thickness(0, 4, 0, 0)
        };
        lblNombre.SetAppThemeColor(Label.TextColorProperty, Color.FromArgb("#0F172A"), Color.FromArgb("#F1F5F9"));

        decimal precioVisible = prod.EsPesable ? prod.PrecioVenta * 1000m : prod.PrecioVenta;
        string textoPrecio = prod.EsPesable
            ? $"{MonedaHelper.Formatear(precioVisible, conSigno: true)}/Kg"
            : MonedaHelper.Formatear(precioVisible, conSigno: true);

        var lblPrecio = new Label
        {
            Text = textoPrecio,
            FontSize = 15,
            FontAttributes = FontAttributes.Bold,
            HorizontalTextAlignment = TextAlignment.Center
        };
        lblPrecio.SetAppThemeColor(Label.TextColorProperty, Color.FromArgb("#1D4ED8"), Color.FromArgb("#60A5FA"));

        bool disponible = !prod.ControlarStock || prod.Stock > 0;
        string textoStock = !prod.ControlarStock
            ? "Sin control stock"
            : (prod.EsPesable
                ? $"Stock: {(prod.Stock / 1000.0):0.0} kg"
                : $"Stock: {prod.Stock} un.");

        var lblStock = new Label
        {
            Text = textoStock,
            FontSize = 11,
            FontAttributes = FontAttributes.Bold,
            TextColor = disponible ? Color.FromArgb("#10B981") : Color.FromArgb("#EF4444"),
            HorizontalTextAlignment = TextAlignment.Center
        };

        var btnAgregar = new Button
        {
            Text = "Agregar",
            FontAttributes = FontAttributes.Bold,
            FontSize = 12,
            HeightRequest = 34,
            CornerRadius = 9,
            Margin = new Thickness(0, 4, 0, 0),
            IsEnabled = disponible
        };
        btnAgregar.SetAppThemeColor(Button.BackgroundColorProperty, Color.FromArgb("#EFF6FF"), Color.FromArgb("#172554"));
        btnAgregar.SetAppThemeColor(Button.TextColorProperty, Color.FromArgb("#2563EB"), Color.FromArgb("#93C5FD"));

        btnAgregar.Clicked += (_, _) => AgregarProductoAlCarrito(prod, prod.EsPesable ? 250 : 1);

        if (disponible)
        {
            var tapTarjeta = new TapGestureRecognizer();
            tapTarjeta.Tapped += async (_, _) => await AbrirModalCantidadAsync(prod);
            tarjeta.GestureRecognizers.Add(tapTarjeta);
            vistaVisualProducto.GestureRecognizers.Add(tapTarjeta);
        }

        stack.Children.Add(vistaVisualProducto);
        stack.Children.Add(lblNombre);
        stack.Children.Add(lblPrecio);
        stack.Children.Add(lblStock);
        stack.Children.Add(btnAgregar);

        tarjeta.Content = stack;
        return tarjeta;
    }

    private void RenderizarProductos()
    {
        FlexProductos.Children.Clear();

        foreach (var prod in _productos)
        {
            FlexProductos.Children.Add(CrearTarjetaProducto(prod));
        }
    }

    private async Task AbrirModalAsync(Page modal)
    {
        var paginaActiva = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
        await paginaActiva.Navigation.PushModalAsync(modal);
    }

    private async Task<Producto?> ObtenerProductoParaCarritoAsync(int productoId)
    {
        var enLista = _productos.FirstOrDefault(p => p.ProductoID == productoId);
        if (enLista is not null)
        {
            _cacheProductos[productoId] = enLista;
            return enLista;
        }

        if (_cacheProductos.TryGetValue(productoId, out var enCache))
            return enCache;

        if (_services is null)
            return null;

        using var scope = _services.CreateScope();
        var prodService = scope.ServiceProvider.GetRequiredService<ProductoService>();
        var todos = await prodService.ObtenerProductosActivosAsync();
        var encontrado = todos.FirstOrDefault(p => p.ProductoID == productoId);
        if (encontrado is not null)
            _cacheProductos[productoId] = encontrado;

        return encontrado;
    }

    private async Task AbrirModalCantidadAsync(Producto prod)
    {
        if (prod.ControlarStock && prod.Stock <= 0)
            return;

        _cacheProductos[prod.ProductoID] = prod;

        var existente = _carrito.FirstOrDefault(c => c.ProductoId == prod.ProductoID);
        int inicial = existente?.Cantidad ?? (prod.EsPesable ? 250 : 1);

        var modal = new CantidadModal(prod, inicial);
        await AbrirModalAsync(modal);
        int? resultado = await modal.EsperarResultadoAsync();

        if (resultado is > 0)
        {
            EstablecerCantidadEnCarrito(prod, resultado.Value);
        }
    }

    private void EstablecerCantidadEnCarrito(Producto prod, int cantidad)
    {
        if (cantidad <= 0 || (prod.ControlarStock && prod.Stock <= 0))
            return;

        int cantidadFinal = prod.ControlarStock ? Math.Min(prod.Stock, cantidad) : cantidad;
        var existente = _carrito.FirstOrDefault(c => c.ProductoId == prod.ProductoID);
        if (existente is not null)
        {
            existente.Cantidad = cantidadFinal;
        }
        else
        {
            _carrito.Add(new CarritoItem
            {
                ProductoId = prod.ProductoID,
                Nombre = prod.Nombre,
                PrecioUnitario = prod.PrecioVenta,
                Cantidad = cantidadFinal,
                EsPesable = prod.EsPesable
            });
        }

        ActualizarCarritoUI();
    }

    private void AgregarProductoAlCarrito(Producto prod, int cantidad)
    {
        if (cantidad <= 0 || (prod.ControlarStock && prod.Stock <= 0))
            return;

        _cacheProductos[prod.ProductoID] = prod;
        int tope = prod.ControlarStock ? prod.Stock : int.MaxValue;

        var existente = _carrito.FirstOrDefault(c => c.ProductoId == prod.ProductoID);
        if (existente is not null)
        {
            existente.Cantidad = Math.Min(tope, existente.Cantidad + cantidad);
        }
        else
        {
            _carrito.Add(new CarritoItem
            {
                ProductoId = prod.ProductoID,
                Nombre = prod.Nombre,
                PrecioUnitario = prod.PrecioVenta,
                Cantidad = Math.Min(tope, cantidad),
                EsPesable = prod.EsPesable
            });
        }

        ActualizarCarritoUI();
    }

    private void RecalcularPreciosCarrito()
    {
        foreach (var item in _carrito)
        {
            var prod = _productos.FirstOrDefault(p => p.ProductoID == item.ProductoId)
                ?? _cacheProductos.GetValueOrDefault(item.ProductoId);
            if (prod is null)
                continue;

            var (precioEff, _) = ListaPrecioHelper.CalcularPrecioEfectivo(prod, item.Cantidad, _clienteSeleccionado, _configPos);
            item.PrecioUnitario = precioEff;
        }
    }

    private void ActualizarCarritoUI()
    {
        RecalcularPreciosCarrito();
        StackCarritoItems.Children.Clear();

        bool hayItems = _carrito.Count > 0;
        StackCarritoVacio.IsVisible = !hayItems;
        ScrollCarritoItems.IsVisible = hayItems;

        int totalUnidades = 0;
        int subtotal = 0;
        int descuento = 0;

        foreach (var item in _carrito)
        {
            totalUnidades += item.Cantidad;
            int paso = item.EsPesable ? 50 : 1;
            int subtotalItem = (int)Math.Round(item.PrecioUnitario * item.Cantidad, MidpointRounding.AwayFromZero);

            subtotal += subtotalItem;

            var fila = new Border
            {
                StrokeThickness = 1,
                StrokeShape = new RoundRectangle { CornerRadius = 10 },
                Padding = new Thickness(8, 6)
            };
            fila.SetAppThemeColor(Border.BackgroundColorProperty, Color.FromArgb("#F8FAFC"), Color.FromArgb("#273549"));
            fila.SetAppThemeColor(Border.StrokeProperty, Color.FromArgb("#E2E8F0"), Color.FromArgb("#334155"));

            var grid = new Grid
            {
                ColumnDefinitions =
                [
                    new ColumnDefinition(GridLength.Star),
                    new ColumnDefinition(GridLength.Auto),
                    new ColumnDefinition(GridLength.Auto),
                    new ColumnDefinition(GridLength.Auto),
                    new ColumnDefinition(GridLength.Auto)
                ],
                ColumnSpacing = 4,
                VerticalOptions = LayoutOptions.Center
            };

            var lblNombre = new Label
            {
                Text = item.Nombre,
                FontSize = 12,
                FontAttributes = FontAttributes.Bold,
                VerticalOptions = LayoutOptions.Center,
                LineBreakMode = LineBreakMode.TailTruncation
            };
            lblNombre.SetAppThemeColor(Label.TextColorProperty, Color.FromArgb("#0F172A"), Color.FromArgb("#F1F5F9"));

            var btnMenos = new Button
            {
                Text = "-",
                WidthRequest = 26,
                HeightRequest = 26,
                Padding = new Thickness(0),
                CornerRadius = 6
            };
            btnMenos.SetAppThemeColor(Button.BackgroundColorProperty, Color.FromArgb("#E2E8F0"), Color.FromArgb("#334155"));
            btnMenos.SetAppThemeColor(Button.TextColorProperty, Color.FromArgb("#0F172A"), Color.FromArgb("#F1F5F9"));
            btnMenos.Clicked += (_, _) =>
            {
                item.Cantidad -= paso;
                if (item.Cantidad <= 0)
                    _carrito.Remove(item);
                ActualizarCarritoUI();
            };

            var lblCant = new Label
            {
                Text = item.EsPesable ? $"{item.Cantidad}g" : item.Cantidad.ToString(),
                FontSize = 11,
                FontAttributes = FontAttributes.Bold,
                VerticalOptions = LayoutOptions.Center,
                HorizontalTextAlignment = TextAlignment.Center,
                MinimumWidthRequest = 26
            };
            lblCant.SetAppThemeColor(Label.TextColorProperty, Color.FromArgb("#0F172A"), Color.FromArgb("#F1F5F9"));
            var tapCant = new TapGestureRecognizer();
            tapCant.Tapped += async (_, _) =>
            {
                var prodDb = await ObtenerProductoParaCarritoAsync(item.ProductoId);
                if (prodDb is not null)
                    await AbrirModalCantidadAsync(prodDb);
            };
            lblCant.GestureRecognizers.Add(tapCant);
            lblNombre.GestureRecognizers.Add(tapCant);

            var btnMas = new Button
            {
                Text = "+",
                WidthRequest = 26,
                HeightRequest = 26,
                Padding = new Thickness(0),
                CornerRadius = 6
            };
            btnMas.SetAppThemeColor(Button.BackgroundColorProperty, Color.FromArgb("#E2E8F0"), Color.FromArgb("#334155"));
            btnMas.SetAppThemeColor(Button.TextColorProperty, Color.FromArgb("#0F172A"), Color.FromArgb("#F1F5F9"));
            btnMas.Clicked += (_, _) =>
            {
                var prodDb = _productos.FirstOrDefault(p => p.ProductoID == item.ProductoId)
                    ?? _cacheProductos.GetValueOrDefault(item.ProductoId);
                int maxStock = prodDb is not null && prodDb.ControlarStock ? prodDb.Stock : int.MaxValue;
                item.Cantidad = Math.Min(maxStock, item.Cantidad + paso);
                ActualizarCarritoUI();
            };

            var lblSub = new Label
            {
                Text = MonedaHelper.Formatear(subtotalItem, conSigno: true),
                FontSize = 12,
                FontAttributes = FontAttributes.Bold,
                VerticalOptions = LayoutOptions.Center
            };
            lblSub.SetAppThemeColor(Label.TextColorProperty, Color.FromArgb("#1D4ED8"), Color.FromArgb("#60A5FA"));
            fila.GestureRecognizers.Add(tapCant);
            lblSub.GestureRecognizers.Add(tapCant);

            grid.SetColumn(lblNombre, 0);
            grid.SetColumn(btnMenos, 1);
            grid.SetColumn(lblCant, 2);
            grid.SetColumn(btnMas, 3);
            grid.SetColumn(lblSub, 4);

            grid.Children.Add(lblNombre);
            grid.Children.Add(btnMenos);
            grid.Children.Add(lblCant);
            grid.Children.Add(btnMas);
            grid.Children.Add(lblSub);

            fila.Content = grid;
            StackCarritoItems.Children.Add(fila);
        }

        int total = Math.Max(0, subtotal - descuento);

        LblCantItems.Text = totalUnidades.ToString();
        LblSubtotal.Text = MonedaHelper.Formatear(subtotal, conSigno: true);
        LblDescuento.Text = descuento > 0 ? $"-{MonedaHelper.Formatear(descuento, conSigno: true)}" : "$ 0";
        LblTotal.Text = MonedaHelper.Formatear(total, conSigno: true);
    }

    private async void OnBuscarTextChanged(object? sender, TextChangedEventArgs e)
    {
        await CargarCatalogoAsync();
    }

    private async void OnBuscarCompleted(object? sender, EventArgs e)
    {
        string codigo = (TxtBuscarProducto.Text ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(codigo) || _services is null)
            return;

        using var scope = _services.CreateScope();
        var productoService = scope.ServiceProvider.GetRequiredService<ProductoService>();
        var resultados = await productoService.ObtenerProductosActivosAsync(filtro: codigo);

        var match = resultados.FirstOrDefault(p =>
            p.CodigoBarra.Equals(codigo, StringComparison.OrdinalIgnoreCase))
            ?? resultados.FirstOrDefault();

        if (match is not null)
        {
            AgregarProductoAlCarrito(match, match.EsPesable ? 250 : 1);
            TxtBuscarProducto.Text = string.Empty;
        }
    }

    private void OnVendedorChanged(object? sender, EventArgs e) { }

    private async void OnTicketsClicked(object? sender, EventArgs e)
    {
        if (_services is null)
            return;

        var vendedores = (PkrVendedor.ItemsSource as IEnumerable<string>) ?? [];
        string? vendedorActual = PkrVendedor.SelectedItem?.ToString();
        await AbrirModalAsync(new HistorialTicketsModal(_services, vendedores, vendedorActual));
    }

    private async void OnVentasEnEsperaClicked(object? sender, EventArgs e)
    {
        if (_services is null)
            return;

        string vendedorActual = PkrVendedor.SelectedItem?.ToString()
            ?? _usuarioActual?.NombreCompleto
            ?? _usuarioActual?.NombreUsuario
            ?? "Vendedor";
        string usuarioOperador = _usuarioActual?.NombreUsuario ?? vendedorActual;
        var paginaActiva = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;

        if (_carrito.Count > 0)
        {
            string? referencia = await paginaActiva.DisplayPromptAsync(
                "Poner Venta en Espera",
                "Referencia para identificar esta venta:",
                "Guardar",
                "Cancelar",
                initialValue: "Cliente en sala",
                maxLength: 80);

            if (referencia is null)
                return;

            var items = _carrito.Select(c => new ItemCarritoVenta
            {
                ProductoID = c.ProductoId,
                Nombre = c.Nombre,
                Cantidad = c.Cantidad,
                PrecioUnitario = c.PrecioUnitario,
                EsPesable = c.EsPesable
            }).ToList();

            try
            {
                using var scope = _services.CreateScope();
                var ventaService = scope.ServiceProvider.GetRequiredService<VentaService>();
                await ventaService.GuardarVentaEnEsperaAsync(
                    items,
                    vendedorActual,
                    usuarioOperador,
                    referencia,
                    _ventaEnEsperaId);

                _ventaEnEsperaId = null;
                _carrito.Clear();
                ActualizarCarritoUI();

                await paginaActiva.DisplayAlertAsync(
                    "Venta en Espera",
                    $"Venta guardada para '{vendedorActual}'. Puedes reanudarla desde cualquier equipo.",
                    "Aceptar");
            }
            catch (Exception ex)
            {
                await paginaActiva.DisplayAlertAsync("Error", $"No se pudo pausar la venta:\n{ex.Message}", "Aceptar");
            }

            return;
        }

        var modal = new VentasEnEsperaModal(_services, vendedorActual);
        await AbrirModalAsync(modal);
        int? ventaId = await modal.EsperarResultadoAsync();
        if (ventaId is not > 0)
            return;

        try
        {
            using var scope = _services.CreateScope();
            var ventaService = scope.ServiceProvider.GetRequiredService<VentaService>();
            var res = await ventaService.RecuperarVentaEnEsperaAsync(ventaId.Value, vendedorActual);

            if (!res.Exito || res.Venta is null)
            {
                await paginaActiva.DisplayAlertAsync("Aviso", res.Mensaje, "Aceptar");
                return;
            }

            _ventaEnEsperaId = res.Venta.VentaID;
            _carrito.Clear();
            foreach (var d in res.Detalles)
            {
                _carrito.Add(new CarritoItem
                {
                    ProductoId = d.ProductoID,
                    Nombre = d.NombreProducto,
                    PrecioUnitario = d.PrecioUnitario,
                    Cantidad = d.Cantidad,
                    EsPesable = string.Equals(d.Unidad, "gr", StringComparison.OrdinalIgnoreCase)
                });
            }

            ActualizarCarritoUI();
        }
        catch (Exception ex)
        {
            await paginaActiva.DisplayAlertAsync("Error", $"No se pudo reanudar la venta:\n{ex.Message}", "Aceptar");
        }
    }

    private void OnLimpiarCarritoClicked(object? sender, EventArgs e)
    {
        _ventaEnEsperaId = null;
        _carrito.Clear();
        ActualizarCarritoUI();
    }

    private async void OnSeleccionarClienteClicked(object? sender, EventArgs e)
    {
        if (_services is null)
            return;

        var modal = new Modals.SeleccionarClienteModal(_services, permitirConsumidorFinal: true);
        await AbrirModalAsync(modal);
        var resultado = await modal.EsperarResultadoAsync();
        if (resultado is null)
            return;

        _clienteSeleccionado = resultado.EsConsumidorFinal ? null : resultado.Cliente;
        ActualizarBotonCliente();
        ActualizarCarritoUI();
    }

    private void ActualizarBotonCliente()
    {
        BtnClienteVenta.Text = _clienteSeleccionado is null
            ? "Cliente: Consumidor Final"
            : $"Cliente: {_clienteSeleccionado.Nombre} ({_clienteSeleccionado.Rut})";
    }

    private async void OnGenerarTicketClicked(object? sender, EventArgs e)
    {
        if (_procesandoTicket)
            return;

        if (_carrito.Count == 0)
        {
            await DisplayAlertAsync("Carro vacío", "Selecciona al menos un producto antes de generar el ticket.", "Aceptar");
            return;
        }

        if (_services is null)
        {
            await DisplayAlertAsync("Error", "No se pudo resolver el contenedor de servicios.", "Aceptar");
            return;
        }

        string vendedor = PkrVendedor.SelectedItem?.ToString()
            ?? _usuarioActual?.NombreCompleto
            ?? _usuarioActual?.NombreUsuario
            ?? "Vendedor";
        string usuarioOperador = _usuarioActual?.NombreUsuario ?? vendedor;

        var items = _carrito.Select(c => new ItemCarritoVenta
        {
            ProductoID = c.ProductoId,
            Nombre = c.Nombre,
            Cantidad = c.Cantidad,
            PrecioUnitario = c.PrecioUnitario,
            EsPesable = c.EsPesable
        }).ToList();

        _procesandoTicket = true;
        try
        {
            using var scope = _services.CreateScope();
            var ventaService = scope.ServiceProvider.GetRequiredService<VentaService>();
            var venta = await ventaService.GenerarTicketAsync(
                items,
                vendedor,
                usuarioOperador,
                clienteNombre: _clienteSeleccionado?.Nombre ?? "Consumidor Final",
                clienteRut: _clienteSeleccionado?.Rut ?? string.Empty,
                ventaEnEsperaId: _ventaEnEsperaId,
                clienteId: _clienteSeleccionado?.ClienteID);

            _ventaEnEsperaId = null;
            _clienteSeleccionado = null;
            ActualizarBotonCliente();
            _carrito.Clear();
            ActualizarCarritoUI();
            await CargarCatalogoAsync();

            await AbrirModalAsync(new PreVentaModal(venta));
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Error al generar ticket", ex.Message, "Aceptar");
        }
        finally
        {
            _procesandoTicket = false;
        }
    }

    private async void OnVistaPreviaClicked(object? sender, EventArgs e)
    {
        if (_carrito.Count == 0)
        {
            await DisplayAlertAsync("Vista Previa", "Agrega productos al carrito para ver la vista previa de la boleta.", "Entendido");
            return;
        }

        try
        {
            ConfiguracionPos config = new();
            if (_services is not null)
            {
                using var scope = _services.CreateScope();
                var cfgService = scope.ServiceProvider.GetRequiredService<ConfiguracionService>();
                config = await cfgService.ObtenerConfiguracionAsync();
            }

            int total = _carrito.Sum(i => (int)Math.Round(i.PrecioUnitario * i.Cantidad, MidpointRounding.AwayFromZero));
            int neto = (int)Math.Round(total / (1m + config.PorcentajeIva / 100m), MidpointRounding.AwayFromZero);
            int iva = total - neto;

            var ventaPreview = new Venta
            {
                NroTicket = 0,
                TipoDocumento = 0,
                Documento = "Ticket de Atención",
                FecDoc = DateTime.Now,
                SubTotal = total,
                Descuento = 0,
                Neto = neto,
                Iva = iva,
                Total = total,
                Vendedor = PkrVendedor.SelectedItem as string ?? "Vendedor",
                ClienteID = _clienteSeleccionado?.ClienteID,
                ClienteNombre = _clienteSeleccionado?.Nombre ?? "Consumidor Final",
                ClienteRut = _clienteSeleccionado?.Rut ?? string.Empty,
                MedioPago = "Por definir en Caja"
            };

            var detallesPreview = _carrito.Select(i => new VentaDetalle
            {
                ProductoID = i.ProductoId,
                NombreProducto = i.Nombre,
                Cantidad = i.Cantidad,
                PrecioUnitario = i.PrecioUnitario,
                SubTotal = (int)Math.Round(i.PrecioUnitario * i.Cantidad, MidpointRounding.AwayFromZero),
                Unidad = i.EsPesable ? "gr" : "UN"
            }).ToList();

            await AbrirModalAsync(new BoletaPreviewModal(config, ventaPreview, detallesPreview));
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Vista Previa", $"No se pudo generar la vista previa: {ex.Message}", "Aceptar");
        }
    }

    private async void OnReservarPedidoClicked(object? sender, EventArgs e)
    {
        if (_procesandoReserva)
            return;

        if (_carrito.Count == 0)
        {
            await DisplayAlertAsync("Carro vacío", "Agrega productos al carrito para registrar una reserva o encargo.", "Aceptar");
            return;
        }

        if (_services is null)
        {
            await DisplayAlertAsync("Error", "No se pudo resolver el contenedor de servicios.", "Aceptar");
            return;
        }

        int total = _carrito.Sum(i => (int)Math.Round(i.PrecioUnitario * i.Cantidad, MidpointRounding.AwayFromZero));
        var modal = new Modals.ReservarPedidoModal(_services, _carrito.Count, total, _clienteSeleccionado);
        await AbrirModalAsync(modal);
        var res = await modal.EsperarResultadoAsync();
        if (res is null)
            return;

        string vendedor = PkrVendedor.SelectedItem?.ToString()
            ?? _usuarioActual?.NombreCompleto
            ?? _usuarioActual?.NombreUsuario
            ?? "Vendedor";
        string usuarioOperador = _usuarioActual?.NombreUsuario ?? vendedor;

        var items = _carrito.Select(c => new ItemCarritoVenta
        {
            ProductoID = c.ProductoId,
            Nombre = c.Nombre,
            Cantidad = c.Cantidad,
            PrecioUnitario = c.PrecioUnitario,
            EsPesable = c.EsPesable
        }).ToList();

        _procesandoReserva = true;
        try
        {
            using var scope = _services.CreateScope();
            var pedidoService = scope.ServiceProvider.GetRequiredService<PedidoService>();
            var pedido = await pedidoService.CrearPedidoAsync(
                carrito: items,
                vendedor: vendedor,
                usuarioOperador: usuarioOperador,
                clienteId: res.Cliente?.ClienteID,
                clienteNombre: res.Cliente?.Nombre ?? "Consumidor Final",
                clienteRut: res.Cliente?.Rut ?? string.Empty,
                fechaEntrega: res.FechaEntrega,
                requiereDespacho: res.RequiereDespacho,
                direccionDespacho: res.DireccionDespacho,
                telefonoContacto: res.TelefonoContacto,
                abono: res.Abono,
                observacion: res.Observacion);

            SistemaPOS.Core.Models.Venta? ventaAbono = null;
            if (res.Abono > 0)
                ventaAbono = await pedidoService.EnviarAbonoACajaAsync(pedido.PedidoID, res.Abono, usuarioOperador);

            _ventaEnEsperaId = null;
            _clienteSeleccionado = null;
            ActualizarBotonCliente();
            _carrito.Clear();
            ActualizarCarritoUI();
            await CargarCatalogoAsync();

            if (ventaAbono is not null)
            {
                await AbrirModalAsync(new PreVentaModal(ventaAbono));
            }
            else
            {
                await DisplayAlertAsync(
                    "Pedido Registrado",
                    $"Pedido #{pedido.NroPedido:0000} creado para {pedido.ClienteNombre}.\nEntrega: {pedido.FechaEntrega:dd/MM/yyyy}\nSaldo pendiente: {MonedaHelper.Formatear(pedido.SaldoPendiente, conSigno: true)}",
                    "Aceptar");
            }
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Error al reservar", ex.Message, "Aceptar");
        }
        finally
        {
            _procesandoReserva = false;
        }
    }

    private sealed class CarritoItem
    {
        public int ProductoId { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public decimal PrecioUnitario { get; set; }
        public int Cantidad { get; set; }
        public bool EsPesable { get; set; }
    }
}