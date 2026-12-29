using SistemaPOS.Core.Helpers;
using SistemaPOS.Core.Services;

namespace SistemaPOS.Maui.Modals;

public sealed record PagoMultipleResultado(
    DesglosePagoMultiple Desglose,
    int TotalIngresado,
    int Vuelto,
    string ResumenTexto);

public partial class PagoMultipleModal : ContentPage
{
    private enum TipoMedioPago { Efectivo, Debito, Credito, Transferencia, CreditoComercial }

    private sealed record TramoPago(TipoMedioPago Tipo, string Etiqueta, int Monto);

    private readonly int _totalAPagar;
    private readonly List<TramoPago> _tramos = [];
    private readonly TaskCompletionSource<PagoMultipleResultado?> _tcs = new();

    private TipoMedioPago _medioSeleccionado = TipoMedioPago.Efectivo;
    private bool _formateandoMonto;
    private bool _cerrando;

    public PagoMultipleModal(int totalAPagar, DesglosePagoMultiple? desgloseInicial = null, bool permitirCreditoLocal = true)
    {
        InitializeComponent();
        _totalAPagar = Math.Max(0, totalAPagar);
        BtnMedioCreditoComercial.IsVisible = permitirCreditoLocal;

        if (desgloseInicial is not null)
        {
            if (desgloseInicial.Efectivo > 0)
                _tramos.Add(new TramoPago(TipoMedioPago.Efectivo, "Efectivo", desgloseInicial.Efectivo));
            if (desgloseInicial.Tarjeta > 0)
                _tramos.Add(new TramoPago(TipoMedioPago.Debito, "Tarjeta", desgloseInicial.Tarjeta));
            if (desgloseInicial.Transferencia > 0)
                _tramos.Add(new TramoPago(TipoMedioPago.Transferencia, "Transferencia", desgloseInicial.Transferencia));
            if (desgloseInicial.CreditoComercial > 0)
                _tramos.Add(new TramoPago(TipoMedioPago.CreditoComercial, "A Plazo (Créd. Local)", desgloseInicial.CreditoComercial));
        }

        ActualizarEstadoCompleto();
    }

    public Task<PagoMultipleResultado?> EsperarResultadoAsync() => _tcs.Task;

    protected override bool OnBackButtonPressed()
    {
        CerrarConResultado(null);
        return true;
    }

    private int TotalIngresado => _tramos.Sum(t => t.Monto);
    private int FaltaPorCubrir => Math.Max(0, _totalAPagar - TotalIngresado);
    private int Vuelto => Math.Max(0, TotalIngresado - _totalAPagar);

    private void OnSeleccionarMedioClicked(object? sender, EventArgs e)
    {
        if (FaltaPorCubrir <= 0)
            return;

        _medioSeleccionado = sender switch
        {
            var b when b == BtnMedioDebito => TipoMedioPago.Debito,
            var b when b == BtnMedioCredito => TipoMedioPago.Credito,
            var b when b == BtnMedioTransferencia => TipoMedioPago.Transferencia,
            var b when b == BtnMedioCreditoComercial => TipoMedioPago.CreditoComercial,
            _ => TipoMedioPago.Efectivo
        };

        OcultarAviso();
        ActualizarEstilosMedios();
        SugerirMontoRestante();
    }

    private void SugerirMontoRestante()
    {
        int falta = FaltaPorCubrir;
        _formateandoMonto = true;
        try
        {
            TxtMontoTramo.Text = falta > 0
                ? MonedaHelper.Formatear(falta, conSigno: false)
                : string.Empty;
        }
        finally
        {
            _formateandoMonto = false;
        }

        if (falta > 0)
        {
            TxtMontoTramo.Focus();
        }
    }

    private void OnMontoTramoChanged(object? sender, TextChangedEventArgs e)
    {
        if (_formateandoMonto || sender is not Entry entry)
            return;

        _formateandoMonto = true;
        try
        {
            string actual = entry.Text ?? string.Empty;
            if (string.IsNullOrWhiteSpace(actual))
            {
                entry.Text = string.Empty;
                OcultarAviso();
                return;
            }

            int valor = MonedaHelper.LimpiarEntero(actual);

            // Solo Efectivo puede superar lo que falta por cubrir (para calcular vuelto)
            if (_medioSeleccionado != TipoMedioPago.Efectivo && valor > FaltaPorCubrir)
            {
                valor = FaltaPorCubrir;
                MostrarAviso($"Para {ObtenerNombreMedio(_medioSeleccionado)}, el máximo permitido es {MonedaHelper.Formatear(FaltaPorCubrir, conSigno: true)}. Solo Efectivo permite vuelto.");
            }
            else
            {
                OcultarAviso();
            }

            string formateado = valor == 0 && !actual.Any(char.IsDigit)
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
        finally
        {
            _formateandoMonto = false;
        }
    }

    private void OnAgregarTramoClicked(object? sender, EventArgs e)
    {
        if (FaltaPorCubrir <= 0)
        {
            MostrarAviso("El total ya fue cubierto. Quita un pago si deseas modificar el desglose.");
            return;
        }

        int monto = MonedaHelper.LimpiarEntero(TxtMontoTramo.Text);
        if (monto <= 0)
        {
            MostrarAviso("Ingresa un monto mayor a $ 0.");
            return;
        }

        if (_medioSeleccionado != TipoMedioPago.Efectivo && monto > FaltaPorCubrir)
        {
            MostrarAviso($"El monto no puede superar lo que falta por cubrir ({MonedaHelper.Formatear(FaltaPorCubrir, conSigno: true)}).");
            return;
        }

        string etiqueta = ObtenerNombreMedio(_medioSeleccionado);
        int idxExistente = _tramos.FindIndex(t => t.Tipo == _medioSeleccionado);
        if (idxExistente >= 0)
        {
            var previo = _tramos[idxExistente];
            _tramos[idxExistente] = previo with { Monto = previo.Monto + monto };
        }
        else
        {
            _tramos.Add(new TramoPago(_medioSeleccionado, etiqueta, monto));
        }

        OcultarAviso();
        ActualizarEstadoCompleto();
    }

    private void ActualizarEstadoCompleto()
    {
        LblTotalPagar.Text = MonedaHelper.Formatear(_totalAPagar, conSigno: true);
        LblTotalIngresado.Text = MonedaHelper.Formatear(TotalIngresado, conSigno: true);

        int falta = FaltaPorCubrir;
        int vuelto = Vuelto;
        bool cubierto = falta == 0 && _totalAPagar > 0 || (_totalAPagar == 0 && _tramos.Count > 0);
        bool oscuro = Application.Current?.RequestedTheme == AppTheme.Dark;

        if (vuelto > 0)
        {
            LblTituloFaltaOVuelto.Text = "VUELTO";
            LblValorFaltaOVuelto.Text = MonedaHelper.Formatear(vuelto, conSigno: true);
            CardFaltaOVuelto.Stroke = Color.FromArgb(oscuro ? "#166534" : "#86EFAC");
            CardFaltaOVuelto.BackgroundColor = Color.FromArgb(oscuro ? "#052E16" : "#F0FDF4");
            LblTituloFaltaOVuelto.TextColor = Color.FromArgb(oscuro ? "#6EE7B7" : "#15803D");
            LblValorFaltaOVuelto.TextColor = Color.FromArgb(oscuro ? "#A7F3D0" : "#166534");
        }
        else if (falta == 0)
        {
            LblTituloFaltaOVuelto.Text = "CUBIERTO";
            LblValorFaltaOVuelto.Text = "$ 0";
            CardFaltaOVuelto.Stroke = Color.FromArgb(oscuro ? "#166534" : "#86EFAC");
            CardFaltaOVuelto.BackgroundColor = Color.FromArgb(oscuro ? "#052E16" : "#F0FDF4");
            LblTituloFaltaOVuelto.TextColor = Color.FromArgb(oscuro ? "#6EE7B7" : "#15803D");
            LblValorFaltaOVuelto.TextColor = Color.FromArgb(oscuro ? "#A7F3D0" : "#166534");
        }
        else
        {
            LblTituloFaltaOVuelto.Text = "FALTA POR CUBRIR";
            LblValorFaltaOVuelto.Text = MonedaHelper.Formatear(falta, conSigno: true);
            CardFaltaOVuelto.Stroke = Color.FromArgb(oscuro ? "#B45309" : "#FCD34D");
            CardFaltaOVuelto.BackgroundColor = Color.FromArgb(oscuro ? "#451A03" : "#FEF3C7");
            LblTituloFaltaOVuelto.TextColor = Color.FromArgb(oscuro ? "#FCD34D" : "#B45309");
            LblValorFaltaOVuelto.TextColor = Color.FromArgb(oscuro ? "#FEF3C7" : "#92400E");
        }

        // Si ya está cubierto el 100%, bloquear nuevos medios de pago
        bool puedeAgregar = falta > 0;
        BtnMedioEfectivo.IsEnabled = puedeAgregar;
        BtnMedioDebito.IsEnabled = puedeAgregar;
        BtnMedioCredito.IsEnabled = puedeAgregar;
        BtnMedioTransferencia.IsEnabled = puedeAgregar;
        BtnMedioCreditoComercial.IsEnabled = puedeAgregar;
        TxtMontoTramo.IsEnabled = puedeAgregar;
        BtnAgregarTramo.IsEnabled = puedeAgregar;

        if (!puedeAgregar)
        {
            _formateandoMonto = true;
            TxtMontoTramo.Text = string.Empty;
            _formateandoMonto = false;
            LblInstruccionMonto.Text = "2. MONTO TOTAL CUBIERTO (quita un pago si deseas modificar)";
        }
        else
        {
            SugerirMontoRestante();
        }

        ActualizarEstilosMedios();
        RenderizarTramos();
        BtnConfirmar.IsEnabled = cubierto;
    }

    private void ActualizarEstilosMedios()
    {
        bool oscuro = Application.Current?.RequestedTheme == AppTheme.Dark;
        bool puedeAgregar = FaltaPorCubrir > 0;

        if (puedeAgregar)
        {
            LblInstruccionMonto.Text = _medioSeleccionado == TipoMedioPago.Efectivo
                ? "2. MONTO EN EFECTIVO (PERMITIDO DAR VUELTO)"
                : $"2. MONTO EN {ObtenerNombreMedio(_medioSeleccionado).ToUpperInvariant()} (MÁX. {MonedaHelper.Formatear(FaltaPorCubrir, conSigno: true)})";
        }

        (Button Btn, TipoMedioPago Tipo)[] botones =
        [
            (BtnMedioEfectivo, TipoMedioPago.Efectivo),
            (BtnMedioDebito, TipoMedioPago.Debito),
            (BtnMedioCredito, TipoMedioPago.Credito),
            (BtnMedioTransferencia, TipoMedioPago.Transferencia),
            (BtnMedioCreditoComercial, TipoMedioPago.CreditoComercial)
        ];

        foreach (var (btn, tipo) in botones)
        {
            bool activo = puedeAgregar && tipo == _medioSeleccionado;
            btn.BackgroundColor = activo
                ? Color.FromArgb("#2563EB")
                : Color.FromArgb(oscuro ? "#1E293B" : "#F8FAFC");
            btn.TextColor = activo
                ? Colors.White
                : Color.FromArgb(oscuro ? "#E2E8F0" : "#1E293B");
            btn.BorderColor = activo
                ? Color.FromArgb("#2563EB")
                : Color.FromArgb(oscuro ? "#334155" : "#CBD5E1");
            btn.Opacity = puedeAgregar ? 1.0 : 0.45;
        }
    }

    private void RenderizarTramos()
    {
        bool oscuro = Application.Current?.RequestedTheme == AppTheme.Dark;
        ListaTramosContainer.Children.Clear();

        if (_tramos.Count == 0)
        {
            LblListaVacia.IsVisible = true;
            ListaTramosContainer.Children.Add(LblListaVacia);
            return;
        }

        foreach (var tramo in _tramos.ToList())
        {
            var fila = new Border
            {
                Padding = new Thickness(10, 8),
                StrokeThickness = 1,
                Stroke = Color.FromArgb(oscuro ? "#334155" : "#CBD5E1"),
                BackgroundColor = Color.FromArgb(oscuro ? "#0F172A" : "#FFFFFF"),
                StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 8 }
            };

            var grid = new Grid
            {
                ColumnDefinitions =
                [
                    new ColumnDefinition(GridLength.Star),
                    new ColumnDefinition(GridLength.Auto),
                    new ColumnDefinition(GridLength.Auto)
                ],
                ColumnSpacing = 10
            };

            var lblNombre = new Label
            {
                Text = tramo.Etiqueta,
                FontSize = 13,
                FontAttributes = FontAttributes.Bold,
                VerticalOptions = LayoutOptions.Center,
                TextColor = Color.FromArgb(oscuro ? "#F1F5F9" : "#0F172A")
            };

            var lblMonto = new Label
            {
                Text = MonedaHelper.Formatear(tramo.Monto, conSigno: true),
                FontSize = 13.5,
                FontAttributes = FontAttributes.Bold,
                VerticalOptions = LayoutOptions.Center,
                TextColor = Color.FromArgb("#10B981")
            };

            var btnQuitar = new Button
            {
                Text = "Quitar",
                HeightRequest = 28,
                Padding = new Thickness(10, 0),
                CornerRadius = 6,
                FontSize = 11,
                FontAttributes = FontAttributes.Bold,
                BackgroundColor = Color.FromArgb(oscuro ? "#450A0A" : "#FEE2E2"),
                TextColor = Color.FromArgb(oscuro ? "#FCA5A5" : "#B91C1C")
            };
            btnQuitar.Clicked += (_, _) =>
            {
                _tramos.Remove(tramo);
                OcultarAviso();
                ActualizarEstadoCompleto();
            };

            grid.Add(lblNombre, 0, 0);
            grid.Add(lblMonto, 1, 0);
            grid.Add(btnQuitar, 2, 0);
            fila.Content = grid;
            ListaTramosContainer.Children.Add(fila);
        }
    }

    private void MostrarAviso(string mensaje)
    {
        LblAvisoValidacion.Text = mensaje;
        LblAvisoValidacion.IsVisible = true;
    }

    private void OcultarAviso()
    {
        LblAvisoValidacion.Text = string.Empty;
        LblAvisoValidacion.IsVisible = false;
    }

    private static string ObtenerNombreMedio(TipoMedioPago tipo) => tipo switch
    {
        TipoMedioPago.Efectivo => "Efectivo",
        TipoMedioPago.Debito => "Débito",
        TipoMedioPago.Credito => "Crédito",
        TipoMedioPago.Transferencia => "Transferencia",
        TipoMedioPago.CreditoComercial => "A Plazo (Créd. Local)",
        _ => "Efectivo"
    };

    private void OnConfirmarClicked(object? sender, EventArgs e)
    {
        if (FaltaPorCubrir > 0)
            return;

        int efectivo = _tramos.Where(t => t.Tipo == TipoMedioPago.Efectivo).Sum(t => t.Monto);
        int tarjeta = _tramos.Where(t => t.Tipo is TipoMedioPago.Debito or TipoMedioPago.Credito).Sum(t => t.Monto);
        int transferencia = _tramos.Where(t => t.Tipo == TipoMedioPago.Transferencia).Sum(t => t.Monto);
        int credComercial = _tramos.Where(t => t.Tipo == TipoMedioPago.CreditoComercial).Sum(t => t.Monto);

        var desglose = new DesglosePagoMultiple
        {
            Efectivo = efectivo,
            Tarjeta = tarjeta,
            Transferencia = transferencia,
            CreditoComercial = credComercial
        };

        string resumen = string.Join(" + ", _tramos.Select(t => $"{t.Etiqueta}: {MonedaHelper.Formatear(t.Monto, conSigno: true)}"));
        CerrarConResultado(new PagoMultipleResultado(desglose, TotalIngresado, Vuelto, resumen));
    }

    private void OnCancelarClicked(object? sender, EventArgs e)
    {
        CerrarConResultado(null);
    }

    private async void CerrarConResultado(PagoMultipleResultado? resultado)
    {
        if (_cerrando)
            return;
        _cerrando = true;

        _tcs.TrySetResult(resultado);
        var pagina = Application.Current?.Windows.FirstOrDefault()?.Page ?? this;
        await pagina.Navigation.PopModalAsync();
    }
}
