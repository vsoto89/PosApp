using System.Globalization;
using SistemaPOS.Core.Models;
using SistemaPOS.Core.Helpers;


namespace SistemaPOS.Maui.Modals;

public partial class AbrirCajaModal : ContentPage
{
    private readonly Usuario? _usuario;
    private readonly TaskCompletionSource<int?> _resultadoTcs = new();
    private bool _formateandoMonto;

    public Task<int?> ResultadoAsync => _resultadoTcs.Task;

    public AbrirCajaModal(Usuario? usuario = null)
    {
        _usuario = usuario;
        InitializeComponent();

        int horasAsignadas = _usuario?.HorasTurno > 0 ? _usuario.HorasTurno : 9;
        LblJornadaInfo.Text = $"Jornada configurada: {horasAsignadas} hrs de turno";
    }

    private async void OnIniciarTurnoClicked(object? sender, EventArgs e)
    {
        BtnIniciarTurno.IsEnabled = false;
        try
        {
            if (TxtMontoInicial.IsFocused)
            {
                TxtMontoInicial.Unfocus();
            }
    #if WINDOWS
            if (TxtMontoInicial.Handler?.PlatformView is Microsoft.UI.Xaml.Controls.TextBox nativeBox)
            {
                nativeBox.IsEnabled = false;
                nativeBox.IsEnabled = true;
            }
    #endif

            int montoInicial = MonedaHelper.LimpiarEntero(TxtMontoInicial.Text);
            LblErrorModal.IsVisible = false;
            LblErrorModal.Text = string.Empty;

            if (montoInicial < 0)
            {
                LblErrorModal.Text = "Ingresa un monto inicial entero válido (0 o mayor).";
                LblErrorModal.IsVisible = true;
                return;
            }

            _resultadoTcs.TrySetResult(montoInicial);
            await Navigation.PopModalAsync();
        }
        finally
        {
            BtnIniciarTurno.IsEnabled = true;
        }
    }

    private readonly int? _montoSugeridoAnterior;

    public AbrirCajaModal(Usuario? usuario = null, int? montoSugeridoAnterior = null)
    {
        _usuario = usuario;
        _montoSugeridoAnterior = montoSugeridoAnterior;
        InitializeComponent();

        int horasAsignadas = _usuario?.HorasTurno > 0 ? _usuario.HorasTurno : 9;
        LblJornadaInfo.Text = $"Jornada configurada: {horasAsignadas} hrs de turno";

        if (_montoSugeridoAnterior.HasValue && _montoSugeridoAnterior.Value > 0)
        {
            LblSugerenciaEfectivo.Text =
                $"Último cierre efectivo: {MonedaHelper.Formatear(_montoSugeridoAnterior.Value, conSigno: true)}";
            BorderSugerenciaEfectivo.IsVisible = true;
        }
    }

    private void OnUsarSugerenciaClicked(object? sender, EventArgs e)
    {
        if (!_montoSugeridoAnterior.HasValue)
        {
            return;
        }

        string textoFormateado = MonedaHelper.Formatear(_montoSugeridoAnterior.Value, conSigno: false);
        TxtMontoInicial.Text = textoFormateado;
        TxtMontoInicial.Dispatcher.Dispatch(() =>
        {
            TxtMontoInicial.CursorPosition = textoFormateado.Length;
            TxtMontoInicial.SelectionLength = 0;
        });
    }

    private async void OnCancelarClicked(object? sender, EventArgs e)
    {
        _resultadoTcs.TrySetResult(null);
        await Navigation.PopModalAsync();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await Task.Delay(120);

        Dispatcher.Dispatch(() =>
        {
            TxtMontoInicial.Focus();
    #if WINDOWS
            if (TxtMontoInicial.Handler?.PlatformView is Microsoft.UI.Xaml.Controls.TextBox nativeBox)
            {
                nativeBox.Focus(Microsoft.UI.Xaml.FocusState.Programmatic);
            }
    #endif
        });
    }

    private void OnMontoInicialTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (_formateandoMonto || sender is not Entry entry)
        {
            return;
        }

        _formateandoMonto = true;
        try
        {
            string actual = entry.Text ?? string.Empty;

            if (string.IsNullOrWhiteSpace(actual))
            {
                if (entry.Text != string.Empty)
                {
                    entry.Text = string.Empty;
                }
                return;
            }

            int monto = MonedaHelper.LimpiarEntero(actual);
            string formateado = monto == 0 && !actual.Any(char.IsDigit)
                ? string.Empty
                : MonedaHelper.Formatear(monto, conSigno: false);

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
}