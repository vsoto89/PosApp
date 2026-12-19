using Microsoft.Maui.Controls.Shapes;
using SistemaPOS.Core.Helpers;
using SistemaPOS.Core.Models;
using SistemaPOS.Core.Services;
using SistemaPOS.Maui.Helpers;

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
    private readonly List<CarritoItem> _carrito = [];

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

            var categoriasDb = await productoService.ObtenerCategoriasAsync();
            _categorias = ["General", .. categoriasDb.Where(c => !string.Equals(c, "General", StringComparison.OrdinalIgnoreCase))];

            if (!_categorias.Contains(_categoriaActiva, StringComparer.OrdinalIgnoreCase))
                _categoriaActiva = "General";

            var familiasDb = await productoService.ObtenerFamiliasPorCategoriaAsync(
                string.Equals(_categoriaActiva, "General", StringComparison.OrdinalIgnoreCase) ? null : _categoriaActiva);
            _subFamilias = ["Todas", .. familiasDb.Where(f => !string.Equals(f, "Todas", StringComparison.OrdinalIgnoreCase))];

            if (!_subFamilias.Contains(_subFamiliaActiva, StringComparer.OrdinalIgnoreCase))
                _subFamiliaActiva = "Todas";

            string filtro = (TxtBuscarProducto.Text ?? string.Empty).Trim();
            _productos = await productoService.ObtenerProductosActivosAsync(
                filtro: string.IsNullOrWhiteSpace(filtro) ? null : filtro,
                categoria: _categoriaActiva,
                familia: _subFamiliaActiva);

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

    private void CargarVendedores()
    {
        var vendedores = new List<string>();
        if (!string.IsNullOrWhiteSpace(_usuarioActual?.NombreCompleto))
            vendedores.Add(_usuarioActual.NombreCompleto);

        if (vendedores.Count == 0 && !string.IsNullOrWhiteSpace(_usuarioActual?.NombreUsuario))
            vendedores.Add(_usuarioActual.NombreUsuario);

        if (vendedores.Count == 0)
            vendedores.Add("Caja");

        PkrVendedor.ItemsSource = vendedores;
        PkrVendedor.SelectedIndex = 0;
    }

    private void RenderizarCategorias()
    {
        FlexCategorias.Children.Clear();

        foreach (var cat in _categorias)
        {
            bool activa = string.Equals(cat, _categoriaActiva, StringComparison.OrdinalIgnoreCase);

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

            if (activa)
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
                _subFamiliaActiva = "Todas";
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
                _subFamiliaActiva = fam;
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
            Padding = new Thickness(10, 8, 10, 10),
            Margin = new Thickness(0, 0, 12, 12)
        };
        tarjeta.SetAppThemeColor(Border.BackgroundColorProperty, Colors.White, Color.FromArgb("#273549"));
        tarjeta.SetAppThemeColor(Border.StrokeProperty, Color.FromArgb("#E2E8F0"), Color.FromArgb("#334155"));

        var stack = new VerticalStackLayout { Spacing = 3 };

        var rutaImagen = ImagenProductoHelper.ResolverRutaLocal(prod.ImagenArchivo);

        View vistaVisualProducto;
        if (rutaImagen is not null)
        {
            byte[] bytes = File.ReadAllBytes(rutaImagen);
            vistaVisualProducto = new Border
            {
                HeightRequest = 72,
                StrokeThickness = 0,
                StrokeShape = new RoundRectangle { CornerRadius = 10 },
                BackgroundColor = Colors.White,
                Padding = new Thickness(4),
                HorizontalOptions = LayoutOptions.Fill,
                Content = new Image
                {
                    Source = ImageSource.FromStream(() => new MemoryStream(bytes)),
                    Aspect = Aspect.AspectFit,
                    HorizontalOptions = LayoutOptions.Center,
                    VerticalOptions = LayoutOptions.Center
                }
            };
        }
        else
        {
            var iconLabel = new Label
            {
                Text = prod.EsPesable ? IconosPos.Balanza : IconosPos.Paquete,
                FontFamily = "Segoe Fluent Icons",
                FontSize = 30,
                HorizontalOptions = LayoutOptions.Center,
                HeightRequest = 72,
                VerticalTextAlignment = TextAlignment.Center
            };
            iconLabel.SetAppThemeColor(Label.TextColorProperty, Color.FromArgb("#2563EB"), Color.FromArgb("#60A5FA"));
            vistaVisualProducto = iconLabel;
        }

        var lblNombre = new Label
        {
            Text = prod.Nombre,
            FontSize = 12,
            FontAttributes = FontAttributes.Bold,
            HorizontalTextAlignment = TextAlignment.Center,
            LineBreakMode = LineBreakMode.TailTruncation,
            MaxLines = 1
        };
        lblNombre.SetAppThemeColor(Label.TextColorProperty, Color.FromArgb("#0F172A"), Color.FromArgb("#F1F5F9"));

        int precioUnitario = (int)Math.Round(prod.PrecioVenta, MidpointRounding.AwayFromZero);
        string textoPrecio = prod.EsPesable
            ? $"{MonedaHelper.Formatear(precioUnitario, conSigno: true)}/Kg"
            : MonedaHelper.Formatear(precioUnitario, conSigno: true);

        var lblPrecio = new Label
        {
            Text = textoPrecio,
            FontSize = 15,
            FontAttributes = FontAttributes.Bold,
            HorizontalTextAlignment = TextAlignment.Center
        };
        lblPrecio.SetAppThemeColor(Label.TextColorProperty, Color.FromArgb("#1D4ED8"), Color.FromArgb("#60A5FA"));

        string textoStock = prod.EsPesable
            ? $"Stock: {(prod.Stock / 1000.0):0.0} kg"
            : $"Stock: {prod.Stock} un.";

        var lblStock = new Label
        {
            Text = textoStock,
            FontSize = 11,
            FontAttributes = FontAttributes.Bold,
            TextColor = prod.Stock > 0 ? Color.FromArgb("#10B981") : Color.FromArgb("#EF4444"),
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
            IsEnabled = prod.Stock > 0
        };
        btnAgregar.SetAppThemeColor(Button.BackgroundColorProperty, Color.FromArgb("#EFF6FF"), Color.FromArgb("#172554"));
        btnAgregar.SetAppThemeColor(Button.TextColorProperty, Color.FromArgb("#2563EB"), Color.FromArgb("#93C5FD"));

        btnAgregar.Clicked += (_, _) => AgregarProductoAlCarrito(prod, prod.EsPesable ? 250 : 1);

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

    private void AgregarProductoAlCarrito(Producto prod, int cantidad)
    {
        if (cantidad <= 0 || prod.Stock <= 0)
            return;

        int precioUnitario = (int)Math.Round(prod.PrecioVenta, MidpointRounding.AwayFromZero);
        var existente = _carrito.FirstOrDefault(c => c.ProductoId == prod.ProductoID);
        if (existente is not null)
        {
            existente.Cantidad = Math.Min(prod.Stock, existente.Cantidad + cantidad);
        }
        else
        {
            _carrito.Add(new CarritoItem
            {
                ProductoId = prod.ProductoID,
                Nombre = prod.Nombre,
                PrecioUnitario = precioUnitario,
                Cantidad = Math.Min(prod.Stock, cantidad),
                EsPesable = prod.EsPesable
            });
        }

        ActualizarCarritoUI();
    }

    private void ActualizarCarritoUI()
    {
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
            int subtotalItem = item.EsPesable
                ? (int)Math.Round((item.PrecioUnitario * item.Cantidad) / 1000.0, MidpointRounding.AwayFromZero)
                : item.PrecioUnitario * item.Cantidad;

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
                var prodDb = _productos.FirstOrDefault(p => p.ProductoID == item.ProductoId);
                int maxStock = prodDb?.Stock ?? int.MaxValue;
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

    private async void OnTicketsClicked(object? sender, EventArgs e) =>
        await DisplayAlertAsync("Tickets", "Historial de tickets del vendedor pendiente de conectar.", "Entendido");

    private async void OnVentasEnEsperaClicked(object? sender, EventArgs e) =>
        await DisplayAlertAsync("Ventas en Espera", "Pausa y recuperación de ventas en espera pendiente de conectar.", "Entendido");

    private void OnEnfocarCarritoClicked(object? sender, EventArgs e) =>
        ScrollCarritoItems.ScrollToAsync(0, 0, true);

    private void OnLimpiarCarritoClicked(object? sender, EventArgs e)
    {
        _carrito.Clear();
        ActualizarCarritoUI();
    }

    private async void OnGenerarTicketClicked(object? sender, EventArgs e)
    {
        if (_carrito.Count == 0)
        {
            await DisplayAlertAsync("Carro vacío", "Selecciona al menos un producto antes de generar el ticket.", "Aceptar");
            return;
        }

        await DisplayAlertAsync("Generar Ticket", $"Ticket listo con {_carrito.Count} ítem(s) en total {LblTotal.Text}.", "Aceptar");
    }

    private async void OnVistaPreviaClicked(object? sender, EventArgs e) =>
        await DisplayAlertAsync("Vista Previa", "Vista previa / impresión de ticket pendiente de conectar.", "Entendido");

    private async void OnReservarPedidoClicked(object? sender, EventArgs e)
    {
        if (_carrito.Count == 0)
        {
            await DisplayAlertAsync("Carro vacío", "Agrega productos al carrito para registrar una reserva o encargo.", "Aceptar");
            return;
        }

        await DisplayAlertAsync("Reservar / Encargo", "Flujo de reserva o pedido por encargo pendiente de conectar.", "Entendido");
    }

    private sealed class CarritoItem
    {
        public int ProductoId { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public int PrecioUnitario { get; set; }
        public int Cantidad { get; set; }
        public bool EsPesable { get; set; }
    }
}