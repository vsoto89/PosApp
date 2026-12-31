using SistemaPOS.Core.Helpers;
using SistemaPOS.Core.Models;
using SistemaPOS.Maui.Helpers;

namespace SistemaPOS.Maui.Modals;

public partial class CantidadModal : ContentPage
{
    private readonly Producto _producto;
    private readonly TaskCompletionSource<int?> _tcs = new();
    private readonly int _paso;
    private int _cantidad;
    private bool _actualizandoTexto;

    private int StockMaximo => _producto.ControlarStock ? _producto.Stock : int.MaxValue;

    public CantidadModal(Producto producto, int cantidadInicial)
    {
        _producto = producto;
        _paso = producto.EsPesable ? 50 : 1;
        _cantidad = Math.Clamp(cantidadInicial, 1, Math.Max(1, StockMaximo));

        InitializeComponent();
        ConfigurarCabecera();
        ConstruirBotonesRapidos();
        ConstruirTecladoTactil();
        ActualizarVistaCantidad();
    }

    public Task<int?> EsperarResultadoAsync() => _tcs.Task;

    protected override bool OnBackButtonPressed()
    {
        _tcs.TrySetResult(null);
        return base.OnBackButtonPressed();
    }

    private void ConfigurarCabecera()
    {
        LblNombreProducto.Text = _producto.Nombre;
        LblIconoProducto.Text = _producto.EsPesable ? IconosPos.Balanza : IconosPos.Paquete;

        var imgSource = ImagenProductoHelper.CrearImageSource(_producto.ImagenArchivo, maxDimensionPx: 96);
        if (imgSource is not null)
        {
            ImgProducto.Source = imgSource;
            ImgProducto.IsVisible = true;
            LblIconoProducto.IsVisible = false;
        }

        string stockTexto = !_producto.ControlarStock
            ? "Sin control de stock"
            : (_producto.EsPesable
                ? $"Stock: {(_producto.Stock / 1000.0):0.0} kg"
                : $"Stock: {_producto.Stock} un.");

        decimal precioMostrar = _producto.EsPesable ? _producto.PrecioVenta * 1000m : _producto.PrecioVenta;
        string precioTexto = _producto.EsPesable
            ? $"{MonedaHelper.Formatear(precioMostrar, conSigno: true)}/Kg"
            : MonedaHelper.Formatear(precioMostrar, conSigno: true);

        LblSubProducto.Text = $"Precio: {precioTexto}  |  {stockTexto}";
    }

    private void ConstruirBotonesRapidos()
    {
        int[] opciones = _producto.EsPesable
            ? [100, 200, 250, 500, 1000]
            : [1, 2, 3, 5, 10];

        for (int i = 0; i < opciones.Length; i++)
        {
            int valor = opciones[i];
            string texto = _producto.EsPesable
                ? (valor == 1000 ? "1 Kg" : $"{valor}g")
                : valor.ToString();

            var btn = new Button
            {
                Text = texto,
                HeightRequest = 34,
                CornerRadius = 8,
                FontSize = 12,
                FontAttributes = FontAttributes.Bold,
                Padding = new Thickness(0),
                CommandParameter = valor
            };

            btn.Clicked += (_, _) =>
            {
                _cantidad = Math.Min(StockMaximo, valor);
                ActualizarVistaCantidad();
            };

            Grid.SetColumn(btn, i);
            GridRapidas.Children.Add(btn);
        }
    }

    private void ConstruirTecladoTactil()
    {
        string[,] teclas =
        {
            { "7", "8", "9", "C" },
            { "4", "5", "6", "⌫" },
            { "1", "2", "3", "0" }
        };

        for (int r = 0; r < 3; r++)
        {
            for (int c = 0; c < 4; c++)
            {
                string etiqueta = teclas[r, c];
                bool esAccion = etiqueta is "C" or "⌫";

                var btn = new Button
                {
                    Text = etiqueta,
                    HeightRequest = 40,
                    CornerRadius = 8,
                    FontSize = 15,
                    FontAttributes = FontAttributes.Bold,
                    Padding = new Thickness(0)
                };

                if (esAccion)
                {
                    btn.SetAppThemeColor(Button.BackgroundColorProperty, Color.FromArgb("#FEE2E2"), Color.FromArgb("#450A0A"));
                    btn.SetAppThemeColor(Button.TextColorProperty, Color.FromArgb("#B91C1C"), Color.FromArgb("#FCA5A5"));
                }
                else
                {
                    btn.SetAppThemeColor(Button.BackgroundColorProperty, Color.FromArgb("#F8FAFC"), Color.FromArgb("#1E293B"));
                    btn.SetAppThemeColor(Button.TextColorProperty, Color.FromArgb("#0F172A"), Color.FromArgb("#F1F5F9"));
                    btn.BorderWidth = 1;
                    btn.SetAppThemeColor(Button.BorderColorProperty, Color.FromArgb("#E2E8F0"), Color.FromArgb("#334155"));
                }

                btn.Clicked += (_, _) => ProcesarTeclaTactil(etiqueta);
                Grid.SetRow(btn, r);
                Grid.SetColumn(btn, c);
                GridKeypad.Children.Add(btn);
            }
        }
    }

    private void ProcesarTeclaTactil(string tecla)
    {
        if (tecla == "C")
        {
            _cantidad = 0;
        }
        else if (tecla == "⌫")
        {
            _cantidad /= 10;
        }
        else if (int.TryParse(tecla, out int digito))
        {
            long candidato = (_cantidad * 10L) + digito;
            _cantidad = (int)Math.Min(StockMaximo, candidato);
        }

        ActualizarVistaCantidad();
    }

    private void ActualizarVistaCantidad()
    {
        _actualizandoTexto = true;
        TxtCantidad.Text = _cantidad > 0 ? _cantidad.ToString() : string.Empty;
        _actualizandoTexto = false;

        int total = (int)Math.Round(_producto.PrecioVenta * _cantidad, MidpointRounding.AwayFromZero);
        LblTotalPreview.Text = MonedaHelper.Formatear(total, conSigno: true);

        string cantTexto = _producto.EsPesable ? $"{_cantidad} g" : _cantidad.ToString();
        BtnConfirmar.Text = $"Agregar {cantTexto} a la venta";
        BtnConfirmar.IsEnabled = _cantidad > 0;

        foreach (var child in GridRapidas.Children)
        {
            if (child is Button b && b.CommandParameter is int val)
            {
                bool activo = val == _cantidad;
                if (activo)
                {
                    b.BackgroundColor = Color.FromArgb("#0066FF");
                    b.TextColor = Colors.White;
                    b.BorderWidth = 0;
                }
                else
                {
                    b.SetAppThemeColor(Button.BackgroundColorProperty, Color.FromArgb("#F8FAFC"), Color.FromArgb("#1E293B"));
                    b.SetAppThemeColor(Button.TextColorProperty, Color.FromArgb("#0F172A"), Color.FromArgb("#F1F5F9"));
                    b.BorderWidth = 1;
                    b.SetAppThemeColor(Button.BorderColorProperty, Color.FromArgb("#E2E8F0"), Color.FromArgb("#334155"));
                }
            }
        }
    }

    private void OnCantidadEntryChanged(object? sender, TextChangedEventArgs e)
    {
        if (_actualizandoTexto)
            return;

        int limpio = MonedaHelper.LimpiarEntero(e.NewTextValue);
        _cantidad = Math.Min(StockMaximo, limpio);
        ActualizarVistaCantidad();
    }

    private void OnMenosClicked(object? sender, EventArgs e)
    {
        _cantidad = Math.Max(1, _cantidad - _paso);
        ActualizarVistaCantidad();
    }

    private void OnMasClicked(object? sender, EventArgs e)
    {
        _cantidad = Math.Min(StockMaximo, _cantidad + _paso);
        ActualizarVistaCantidad();
    }

    private void OnToggleKeypadClicked(object? sender, EventArgs e)
    {
        GridKeypad.IsVisible = !GridKeypad.IsVisible;
        BtnToggleKeypad.Text = GridKeypad.IsVisible
            ? "Ocultar Teclado Numérico"
            : "Mostrar Teclado Numérico Táctil";
    }

    private async void OnConfirmarClicked(object? sender, EventArgs e)
    {
        if (_cantidad <= 0)
            return;

        _tcs.TrySetResult(_cantidad);
        await Navigation.PopModalAsync();
    }

    private async void OnCancelarClicked(object? sender, EventArgs e)
    {
        _tcs.TrySetResult(null);
        await Navigation.PopModalAsync();
    }
}
