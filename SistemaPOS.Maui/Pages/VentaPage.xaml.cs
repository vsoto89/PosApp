using Microsoft.Maui.Controls.Shapes;
using SistemaPOS.Core.Helpers;
using SistemaPOS.Core.Models;

namespace SistemaPOS.Maui.Pages;

public partial class VentaPage : ContentPage
{
    private readonly Usuario? _usuarioActual;
    private string _categoriaActiva = "General";
    private string _subFamiliaActiva = "Todas";

    private readonly List<CategoriaItemDemo> _categoriasDemo =
    [
        new("General", "#EDE9FE", "#6D28D9", "#DDD6FE", "#2E1065", "#C4B5FD", "#5B21B6", "#7C3AED", ["Todas"]),
        new("Bebidas", "#E0F2FE", "#0369A1", "#BAE6FD", "#0C4A6E", "#7DD3FC", "#0284C7", "#0284C7", ["Todas", "Gaseosas", "Aguas"]),
        new("Lácteos", "#E0E7FF", "#1D4ED8", "#C7D2FE", "#1E3A8A", "#93C5FD", "#2563EB", "#1D4ED8", ["Todas", "Leche", "Quesos", "Yogurt"]),
        new("Abarrotes", "#FEF3C7", "#B45309", "#FDE68A", "#451A03", "#FCD34D", "#92400E", "#B45309", ["Todas"]),
        new("Snack", "#CCFBF1", "#0F766E", "#99F6E4", "#134E4A", "#5EEAD4", "#0D9488", "#0F766E", ["Todas", "Papas", "Chocolates", "Galletas"]),
        new("Otros", "#FFE4E6", "#BE123C", "#FECDD3", "#4C0519", "#FDA4AF", "#9F1239", "#BE123C", ["Todas"]),
        new("Licores", "#E0F2FE", "#0284C7", "#BAE6FD", "#082F49", "#38BDF8", "#0369A1", "#0369A1", ["Todas"]),
        new("Aseo", "#F3E8FF", "#7E22CE", "#E9D5FF", "#3B0764", "#D8B4FE", "#6B21A8", "#7E22CE", ["Todas"])
    ];

    private readonly List<ProductoItemDemo> _productosDemo =
    [
        new(1, "Coca Cola 350ml", "Bebidas", "Gaseosas", 1200, 48, "780162000101", false, "🥤"),
        new(2, "Papas Lay's 40g", "Snack", "Papas", 1000, 60, "780220000202", false, "🥔"),
        new(3, "Agua Mineral 1.5L", "Bebidas", "Aguas", 1200, 36, "780162000303", false, "💧"),
        new(4, "Chocolate 100g", "Snack", "Chocolates", 1200, 28, "780220000404", false, "🍫"),
        new(5, "Galletas Oreo", "Snack", "Galletas", 1800, 32, "780220000505", false, "🍪"),
        new(6, "Leche Entera 1L", "Lácteos", "Leche", 1520, 74, "780123456781", false, "🥛"),
        new(7, "Queso Gauda 250g", "Lácteos", "Quesos", 3070, 81, "780123456782", false, "🧀"),
        new(8, "Queso a granel", "Lácteos", "Quesos", 9520, 16300, "GEN-660461", true, "⚖️")
    ];

    private readonly List<CarritoItemDemo> _carrito = [];

    public VentaPage(Usuario? usuario = null)
    {
        _usuarioActual = usuario;
        InitializeComponent();

        if (Application.Current is not null)
        {
            Application.Current.RequestedThemeChanged += (_, _) =>
            {
                RenderizarCategorias();
                RenderizarProductos();
                ActualizarCarritoUI();
            };
        }

        CargarVendedores();
        RenderizarCategorias();
        RenderizarProductos();
        ActualizarCarritoUI();
    }

    private void CargarVendedores()
    {
        var vendedores = new List<string>();
        if (!string.IsNullOrWhiteSpace(_usuarioActual?.NombreCompleto))
        {
            vendedores.Add(_usuarioActual.NombreCompleto);
        }
        vendedores.Add("Juan Perez");
        vendedores.Add("Bárbara Canales");

        PkrVendedor.ItemsSource = vendedores;
        PkrVendedor.SelectedIndex = 0;
    }

    private void RenderizarCategorias()
    {
        FlexCategorias.Children.Clear();

        foreach (var cat in _categoriasDemo)
        {
            bool activa = string.Equals(cat.Nombre, _categoriaActiva, StringComparison.OrdinalIgnoreCase);

            var btn = new Button
            {
                Text = cat.Nombre,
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
                btn.BackgroundColor = Color.FromArgb(cat.ColorActivoHex);
                btn.TextColor = Colors.White;
                btn.BorderColor = Color.FromArgb(cat.ColorActivoHex);
            }
            else
            {
                btn.SetAppThemeColor(Button.BackgroundColorProperty, Color.FromArgb(cat.FondoHex), Color.FromArgb(cat.FondoDarkHex));
                btn.SetAppThemeColor(Button.TextColorProperty, Color.FromArgb(cat.TextoHex), Color.FromArgb(cat.TextoDarkHex));
                btn.SetAppThemeColor(Button.BorderColorProperty, Color.FromArgb(cat.BordeHex), Color.FromArgb(cat.BordeDarkHex));
            }

            btn.Clicked += (_, _) =>
            {
                _categoriaActiva = cat.Nombre;
                _subFamiliaActiva = "Todas";
                RenderizarCategorias();
                RenderizarSubFamilias(cat);
                RenderizarProductos();
            };

            FlexCategorias.Children.Add(btn);
        }

        var catActual = _categoriasDemo.FirstOrDefault(c =>
            string.Equals(c.Nombre, _categoriaActiva, StringComparison.OrdinalIgnoreCase));
        if (catActual is not null)
        {
            RenderizarSubFamilias(catActual);
        }
    }

    private void RenderizarSubFamilias(CategoriaItemDemo cat)
    {
        FlexSubFamilias.Children.Clear();

        if (cat.SubFamilias.Count <= 1)
        {
            FlexSubFamilias.IsVisible = false;
            return;
        }

        FlexSubFamilias.IsVisible = true;
        foreach (var fam in cat.SubFamilias)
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

            btn.Clicked += (_, _) =>
            {
                _subFamiliaActiva = fam;
                RenderizarSubFamilias(cat);
                RenderizarProductos();
            };

            FlexSubFamilias.Children.Add(btn);
        }
    }

    private Border CrearTarjetaProducto(ProductoItemDemo prod)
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

        var iconLabel = new Label
        {
            Text = prod.Emoji,
            FontSize = 34,
            HorizontalOptions = LayoutOptions.Center,
            HeightRequest = 56,
            VerticalTextAlignment = TextAlignment.Center
        };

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

        string textoPrecio = prod.EsPesable
            ? $"{MonedaHelper.Formatear(prod.PrecioUnitario, conSigno: true)}/Kg"
            : MonedaHelper.Formatear(prod.PrecioUnitario, conSigno: true);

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
            Text = "🛒 Agregar",
            FontAttributes = FontAttributes.Bold,
            FontSize = 12,
            HeightRequest = 34,
            CornerRadius = 9,
            Margin = new Thickness(0, 4, 0, 0)
        };
        btnAgregar.SetAppThemeColor(Button.BackgroundColorProperty, Color.FromArgb("#EFF6FF"), Color.FromArgb("#172554"));
        btnAgregar.SetAppThemeColor(Button.TextColorProperty, Color.FromArgb("#2563EB"), Color.FromArgb("#93C5FD"));

        btnAgregar.Clicked += (_, _) => AgregarProductoAlCarrito(prod, prod.EsPesable ? 250 : 1);

        stack.Children.Add(iconLabel);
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

        string filtro = (TxtBuscarProducto.Text ?? string.Empty).Trim();

        var query = _productosDemo.AsEnumerable();

        if (!string.Equals(_categoriaActiva, "General", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(p => string.Equals(p.Categoria, _categoriaActiva, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.Equals(_subFamiliaActiva, "Todas", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(p => string.Equals(p.SubFamilia, _subFamiliaActiva, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(filtro))
        {
            query = query.Where(p =>
                p.Nombre.Contains(filtro, StringComparison.OrdinalIgnoreCase) ||
                p.CodigoBarra.Contains(filtro, StringComparison.OrdinalIgnoreCase));
        }

        foreach (var prod in query)
        {
            FlexProductos.Children.Add(CrearTarjetaProducto(prod));
        }
    }

    private void AgregarProductoAlCarrito(ProductoItemDemo prod, int cantidad)
    {
        if (cantidad <= 0)
        {
            return;
        }

        var existente = _carrito.FirstOrDefault(c => c.ProductoId == prod.Id);
        if (existente is not null)
        {
            existente.Cantidad += cantidad;
        }
        else
        {
            _carrito.Add(new CarritoItemDemo
            {
                ProductoId = prod.Id,
                Nombre = prod.Nombre,
                PrecioUnitario = prod.PrecioUnitario,
                Cantidad = cantidad,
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
                {
                    _carrito.Remove(item);
                }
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
                item.Cantidad += paso;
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

    private void OnBuscarTextChanged(object? sender, TextChangedEventArgs e)
    {
        RenderizarProductos();
    }

    private void OnBuscarCompleted(object? sender, EventArgs e)
    {
        string codigo = (TxtBuscarProducto.Text ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(codigo))
        {
            return;
        }

        var match = _productosDemo.FirstOrDefault(p =>
            p.CodigoBarra.Equals(codigo, StringComparison.OrdinalIgnoreCase) ||
            p.Nombre.Contains(codigo, StringComparison.OrdinalIgnoreCase));

        if (match is not null)
        {
            AgregarProductoAlCarrito(match, match.EsPesable ? 250 : 1);
            TxtBuscarProducto.Text = string.Empty;
        }
    }

    private void OnVendedorChanged(object? sender, EventArgs e)
    {
        // Preparado para cambiar carrito/cliente por vendedor cuando conectemos el servicio real
    }

    private async void OnTicketsClicked(object? sender, EventArgs e)
    {
        await DisplayAlertAsync("Tickets", "Historial de tickets del vendedor pendiente de conectar.", "Entendido");
    }

    private async void OnVentasEnEsperaClicked(object? sender, EventArgs e)
    {
        await DisplayAlertAsync("Ventas en Espera", "Pausa y recuperación de ventas en espera pendiente de conectar.", "Entendido");
    }

    private void OnEnfocarCarritoClicked(object? sender, EventArgs e)
    {
        ScrollCarritoItems.ScrollToAsync(0, 0, true);
    }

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

    private async void OnVistaPreviaClicked(object? sender, EventArgs e)
    {
        await DisplayAlertAsync("Vista Previa", "Vista previa / impresión de ticket pendiente de conectar.", "Entendido");
    }

    private async void OnReservarPedidoClicked(object? sender, EventArgs e)
    {
        if (_carrito.Count == 0)
        {
            await DisplayAlertAsync("Carro vacío", "Agrega productos al carrito para registrar una reserva o encargo.", "Aceptar");
            return;
        }

        await DisplayAlertAsync("Reservar / Encargo", "Flujo de reserva o pedido por encargo pendiente de conectar.", "Entendido");
    }

    private sealed record CategoriaItemDemo(
        string Nombre,
        string FondoHex,
        string TextoHex,
        string BordeHex,
        string FondoDarkHex,
        string TextoDarkHex,
        string BordeDarkHex,
        string ColorActivoHex,
        List<string> SubFamilias)
    {
        public string FondoActivaHex { get; } = "#7C3AED";
    }

    private sealed record ProductoItemDemo(
        int Id,
        string Nombre,
        string Categoria,
        string SubFamilia,
        int PrecioUnitario,
        int Stock,
        string CodigoBarra,
        bool EsPesable,
        string Emoji);

    private sealed class CarritoItemDemo
    {
        public int ProductoId { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public int PrecioUnitario { get; set; }
        public int Cantidad { get; set; }
        public bool EsPesable { get; set; }
    }
}