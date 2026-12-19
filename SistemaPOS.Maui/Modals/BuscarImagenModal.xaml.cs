using Microsoft.Maui.Controls.Shapes;
using SistemaPOS.Core.Services;
using SistemaPOS.Maui.Helpers;

namespace SistemaPOS.Maui.Modals;

public partial class BuscarImagenModal : ContentPage
{
    private static readonly HttpClient HttpImagenes = new()
    {
        Timeout = TimeSpan.FromSeconds(15)
    };

    private readonly IServicioBusquedaImagenesProducto _scraper;
    private readonly string? _codigoBarra;
    private readonly TaskCompletionSource<string?> _tcs = new();

    private List<ResultadoImagenProducto> _resultados = [];

    public BuscarImagenModal(
        IServicioBusquedaImagenesProducto scraper,
        string terminoInicial,
        string? codigoBarra = null)
    {
        _scraper = scraper;
        _codigoBarra = codigoBarra;

        InitializeComponent();
        Title = scraper.Origen == OrigenBusquedaImagen.Jumbo
            ? "Buscar imagen en Jumbo"
            : "Buscar imagen en Web";
        TxtBusqueda.Text = terminoInicial;
    }

    public Task<string?> EsperarResultadoAsync() => _tcs.Task;

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (!string.IsNullOrWhiteSpace(TxtBusqueda.Text) && _resultados.Count == 0)
            await EjecutarBusquedaAsync();
    }

    private async Task EjecutarBusquedaAsync()
    {
        string query = (TxtBusqueda.Text ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(query))
            return;

        BtnBuscar.IsEnabled = false;
        LblEstado.Text = "Buscando imágenes...";
        LblResumen.Text = string.Empty;
        FlexResultados.Children.Clear();

        try
        {
            _resultados = await _scraper.BuscarAsync(query);

            if (_resultados.Count == 0)
            {
                LblEstado.Text = "No se encontraron imágenes para ese término.";
                return;
            }

            LblEstado.Text = "Selecciona una opción para añadirla al producto.";
            LblResumen.Text = $"{_resultados.Count} resultado(s)";
            RenderizarResultados();
        }
        catch (Exception ex)
        {
            LblEstado.Text = $"Error al buscar: {ex.Message}";
        }
        finally
        {
            BtnBuscar.IsEnabled = true;
        }
    }

    private void RenderizarResultados()
    {
        FlexResultados.Children.Clear();

        foreach (var item in _resultados)
        {
            var img = new Image
            {
                HeightRequest = 140,
                Aspect = Aspect.AspectFit
            };

            var lbl = new Label
            {
                Text = item.Titulo,
                FontSize = 12,
                HeightRequest = 34, // Misma altura para 1 o 2 líneas
                MaxLines = 2,
                LineBreakMode = LineBreakMode.TailTruncation,
                VerticalTextAlignment = TextAlignment.Start
            };
            lbl.SetAppThemeColor(Label.TextColorProperty, Color.FromArgb("#0F172A"), Color.FromArgb("#F1F5F9"));

            var btn = new Button
            {
                Text = "Añadir al producto",
                BackgroundColor = Color.FromArgb("#6D28D9"),
                TextColor = Colors.White,
                FontAttributes = FontAttributes.Bold,
                HeightRequest = 36,
                CornerRadius = 8
            };

            btn.Clicked += async (_, _) =>
            {
                btn.IsEnabled = false;
                btn.Text = "Descargando...";

                string? guardado = await ImagenProductoHelper.DescargarYGuardarDesdeUrlAsync(
                    HttpImagenes,
                    string.IsNullOrWhiteSpace(item.UrlOriginal) ? item.UrlMiniatura : item.UrlOriginal,
                    _codigoBarra,
                    item.Titulo);

                if (!string.IsNullOrWhiteSpace(guardado))
                {
                    _tcs.TrySetResult(guardado);
                    await Navigation.PopModalAsync();
                }
                else
                {
                    btn.IsEnabled = true;
                    btn.Text = "Añadir al producto";
                    await DisplayAlertAsync("Error", "No se pudo descargar o guardar la imagen.", "Aceptar");
                }
            };

            FlexResultados.Padding = new Thickness(0, 0, 0, 20);

            var card = new Border
            {
                WidthRequest = 340,
                MinimumWidthRequest = 340,
                MaximumWidthRequest = 340,
                StrokeShape = new RoundRectangle { CornerRadius = 12 },
                StrokeThickness = 1,
                Padding = 12,
                Margin = new Thickness(0, 0, 12, 14),
                Content = new Grid
                {
                    RowDefinitions =
                    [
                        new RowDefinition(new GridLength(140)),
                        new RowDefinition(new GridLength(38)),
                        new RowDefinition(GridLength.Auto)
                    ],
                    RowSpacing = 8,
                    Children = { img, lbl, btn }
                }
            };

            Grid.SetRow(img, 0);
            Grid.SetRow(lbl, 1);
            Grid.SetRow(btn, 2);
            card.SetAppThemeColor(Border.BackgroundColorProperty, Colors.White, Color.FromArgb("#1E293B"));
            card.SetAppThemeColor(Border.StrokeProperty, Color.FromArgb("#E2E8F0"), Color.FromArgb("#334155"));

            FlexResultados.Children.Add(card);
            _ = CargarMiniaturaAsync(img, item.UrlMiniatura);
        }
    }

    private async Task CargarMiniaturaAsync(Image target, string url)
    {
        try
        {
            byte[] bytes = await HttpImagenes.GetByteArrayAsync(url);
            Dispatcher.Dispatch(() => target.Source = ImageSource.FromStream(() => new MemoryStream(bytes)));
        }
        catch
        {
            // Dejar tarjeta vacía si el CDN bloquea la miniatura
        }
    }

    private async void OnBuscarClicked(object? sender, EventArgs e) => await EjecutarBusquedaAsync();

    private async void OnCancelarClicked(object? sender, EventArgs e)
    {
        _tcs.TrySetResult(null);
        await Navigation.PopModalAsync();
    }
}