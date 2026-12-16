using System.Globalization;
using Microsoft.Maui.Controls.Shapes;
using Microsoft.Extensions.DependencyInjection;
using SistemaPOS.Core.Helpers;
using SistemaPOS.Core.Models;
using SistemaPOS.Core.Services;

namespace SistemaPOS.Maui.Pages;

public partial class ProductosPage : ContentPage
{
    private const decimal FactorIva = 1.19m;

    private readonly Usuario? _usuarioActual;
    private List<Producto> _productosCache = [];
    private int _productoEditandoId;

    public ProductosPage(Usuario? usuario = null)
    {
        _usuarioActual = usuario;
        InitializeComponent();
        LimpiarFormulario();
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
                p.Nombre.Contains(texto, StringComparison.OrdinalIgnoreCase) ||
                p.CodigoBarra.Contains(texto, StringComparison.OrdinalIgnoreCase));
        }

        var filtrados = query.ToList();
        LblResumenCatalogo.Text = $"{filtrados.Count} de {_productosCache.Count} producto(s) activo(s)";

        StackProductos.Children.Clear();

        if (filtrados.Count == 0)
        {
            StackProductos.Children.Add(new Label
            {
                Text = "No hay productos que coincidan con el filtro.",
                FontSize = 13,
                Margin = new Thickness(8, 12),
                TextColor = Color.FromArgb("#64748B")
            });
            return;
        }

        foreach (var prod in filtrados)
        {
            StackProductos.Children.Add(CrearFilaProducto(prod));
        }
    }

    private Border CrearFilaProducto(Producto prod)
    {
        var fila = new Border
        {
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = 10 },
            Padding = new Thickness(12, 10)
        };
        fila.SetAppThemeColor(Border.BackgroundColorProperty, Color.FromArgb("#F8FAFC"), Color.FromArgb("#273549"));
        fila.SetAppThemeColor(Border.StrokeProperty, Color.FromArgb("#E2E8F0"), Color.FromArgb("#334155"));

        var grid = new Grid
        {
            ColumnDefinitions =
            [
                new ColumnDefinition(new GridLength(2.2, GridUnitType.Star)),
                new ColumnDefinition(new GridLength(1.1, GridUnitType.Star)),
                new ColumnDefinition(new GridLength(1.0, GridUnitType.Star)),
                new ColumnDefinition(new GridLength(1.0, GridUnitType.Star)),
                new ColumnDefinition(new GridLength(1.0, GridUnitType.Star)),
                new ColumnDefinition(GridLength.Auto)
            ],
            ColumnSpacing = 10,
            VerticalOptions = LayoutOptions.Center
        };

        // 1. Nombre y código de barra
        var infoStack = new VerticalStackLayout { Spacing = 2, VerticalOptions = LayoutOptions.Center };
        var lblNombre = new Label
        {
            Text = prod.Nombre,
            FontSize = 13,
            FontAttributes = FontAttributes.Bold,
            LineBreakMode = LineBreakMode.TailTruncation
        };
        lblNombre.SetAppThemeColor(Label.TextColorProperty, Color.FromArgb("#0F172A"), Color.FromArgb("#F1F5F9"));

        var lblCodigo = new Label
        {
            Text = $"{prod.CodigoBarra}  •  {prod.Categoria} / {prod.Familia}",
            FontSize = 11,
            LineBreakMode = LineBreakMode.TailTruncation
        };
        lblCodigo.SetAppThemeColor(Label.TextColorProperty, Color.FromArgb("#64748B"), Color.FromArgb("#94A3B8"));

        infoStack.Children.Add(lblNombre);
        infoStack.Children.Add(lblCodigo);

        // 2. Stock
        string textoStock = prod.EsPesable
            ? (prod.Stock >= 1000 ? $"{(prod.Stock / 1000.0):0.0} Kg" : $"{prod.Stock} g")
            : $"{prod.Stock} un.";

        var lblStock = new Label
        {
            Text = $"Stock: {textoStock}",
            FontSize = 12,
            FontAttributes = FontAttributes.Bold,
            VerticalOptions = LayoutOptions.Center,
            TextColor = prod.Stock > 0 ? Color.FromArgb("#10B981") : Color.FromArgb("#EF4444")
        };

        // 3. Costo neto
        decimal costoVisible = prod.EsPesable ? prod.PrecioCosto * 1000m : prod.PrecioCosto;
        string sufijoUnidad = prod.EsPesable ? "/Kg" : string.Empty;

        var lblCosto = new Label
        {
            Text = $"Costo: {MonedaHelper.Formatear(costoVisible, conSigno: true)}{sufijoUnidad}",
            FontSize = 12,
            VerticalOptions = LayoutOptions.Center
        };
        lblCosto.SetAppThemeColor(Label.TextColorProperty, Color.FromArgb("#334155"), Color.FromArgb("#CBD5E1"));

        // 4. Precio venta c/IVA
        decimal ventaVisible = prod.EsPesable ? prod.PrecioVenta * 1000m : prod.PrecioVenta;

        var lblVenta = new Label
        {
            Text = $"Venta: {MonedaHelper.Formatear(ventaVisible, conSigno: true)}{sufijoUnidad}",
            FontSize = 12,
            FontAttributes = FontAttributes.Bold,
            VerticalOptions = LayoutOptions.Center
        };
        lblVenta.SetAppThemeColor(Label.TextColorProperty, Color.FromArgb("#1D4ED8"), Color.FromArgb("#60A5FA"));

        // 5. Margen calculado
        decimal margen = prod.PorcentajeMargen;
        var lblMargen = new Label
        {
            Text = $"Margen: {margen:0.0}%",
            FontSize = 12,
            FontAttributes = FontAttributes.Bold,
            VerticalOptions = LayoutOptions.Center,
            TextColor = margen >= 0m ? Color.FromArgb("#059669") : Color.FromArgb("#DC2626")
        };

        // 6. Acciones Editar / Eliminar
        var accionesStack = new HorizontalStackLayout { Spacing = 6, VerticalOptions = LayoutOptions.Center };

        var btnEditar = new Button
        {
            Text = "Editar",
            FontSize = 11,
            FontAttributes = FontAttributes.Bold,
            HeightRequest = 30,
            Padding = new Thickness(10, 0),
            CornerRadius = 7,
            BackgroundColor = Color.FromArgb("#2563EB"),
            TextColor = Colors.White
        };
        btnEditar.Clicked += (_, _) => CargarProductoEnFormulario(prod);

        var btnEliminar = new Button
        {
            Text = "Eliminar",
            FontSize = 11,
            FontAttributes = FontAttributes.Bold,
            HeightRequest = 30,
            Padding = new Thickness(10, 0),
            CornerRadius = 7,
            BackgroundColor = Color.FromArgb("#FEE2E2"),
            TextColor = Color.FromArgb("#B91C1C")
        };
        btnEliminar.Clicked += async (_, _) => await EliminarProductoAsync(prod);

        accionesStack.Children.Add(btnEditar);
        accionesStack.Children.Add(btnEliminar);

        grid.SetColumn(infoStack, 0);
        grid.SetColumn(lblStock, 1);
        grid.SetColumn(lblCosto, 2);
        grid.SetColumn(lblVenta, 3);
        grid.SetColumn(lblMargen, 4);
        grid.SetColumn(accionesStack, 5);

        grid.Children.Add(infoStack);
        grid.Children.Add(lblStock);
        grid.Children.Add(lblCosto);
        grid.Children.Add(lblVenta);
        grid.Children.Add(lblMargen);
        grid.Children.Add(accionesStack);

        fila.Content = grid;
        return fila;
    }

    private void CargarProductoEnFormulario(Producto prod)
    {
        _productoEditandoId = prod.ProductoID;
        LblTituloFormulario.Text = $"Editar Producto #{prod.ProductoID}";
        LblErrorForm.IsVisible = false;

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
    }

    private void OnLimpiarFormularioClicked(object? sender, EventArgs e)
    {
        LimpiarFormulario();
    }

    private void LimpiarFormulario()
    {
        _productoEditandoId = 0;
        LblTituloFormulario.Text = "Nuevo Producto";
        LblErrorForm.IsVisible = false;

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
    }

    private void ActualizarEtiquetasPesable(bool esPesable)
    {
        LblCosto.Text = esPesable ? "Costo Neto / Kg ($)" : "Costo Neto ($)";
        LblPrecioVenta.Text = esPesable ? "Precio Venta / Kg c/IVA ($)" : "Precio Venta c/IVA ($)";
        LblStockInput.Text = esPesable ? "Stock Inicial (gramos)" : "Stock Inicial (unidades)";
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

    private async void OnGuardarProductoClicked(object? sender, EventArgs e)
    {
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

            var producto = new Producto
            {
                ProductoID = _productoEditandoId,
                CodigoBarra = TxtCodigoBarra.Text ?? string.Empty,
                Nombre = TxtNombre.Text ?? string.Empty,
                Categoria = TxtCategoria.Text ?? "General",
                Familia = TxtFamilia.Text ?? "General",
                EsPesable = esPesable,
                PrecioCosto = esPesable ? costoIngresado / 1000m : costoIngresado,
                PrecioVenta = esPesable ? ventaIngresada / 1000m : ventaIngresada,
                Stock = stock,
                Estado = true
            };

            await productoService.GuardarProductoAsync(producto);
            LimpiarFormulario();
            await CargarDatosAsync();
        }
        catch (Exception ex)
        {
            MostrarErrorForm(ex.Message);
        }
    }

    private async Task EliminarProductoAsync(Producto prod)
    {
        bool confirmar = await DisplayAlertAsync(
            "Eliminar Producto",
            $"¿Deseas dar de baja '{prod.Nombre}'?",
            "Sí, eliminar",
            "Cancelar");

        if (!confirmar)
            return;

        try
        {
            var productoService = ObtenerProductoService();
            if (productoService is null)
                return;

            await productoService.EliminarProductoAsync(prod.ProductoID);
            if (_productoEditandoId == prod.ProductoID)
            {
                LimpiarFormulario();
            }
            await CargarDatosAsync();
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Error al eliminar", ex.Message, "Aceptar");
        }
    }

    private void OnNuevoProductoClicked(object? sender, EventArgs e)
    {
        LimpiarFormulario();
        TxtCodigoBarra.Focus();
    }

    private void OnFiltroChanged(object? sender, EventArgs e)
    {
        AplicarFiltrosYRenderizar();
    }

    private async void OnRecargarClicked(object? sender, EventArgs e)
    {
        await CargarDatosAsync();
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
}