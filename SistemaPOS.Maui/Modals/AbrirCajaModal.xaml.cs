using System.Globalization;
using SistemaPOS.Core.Models;

namespace SistemaPOS.Maui.Modals;

public partial class AbrirCajaModal : ContentPage
{
    private readonly Usuario? _usuario;
    private readonly TaskCompletionSource<int?> _resultadoTcs = new();

    public Task<int?> ResultadoAsync => _resultadoTcs.Task;

    public AbrirCajaModal(Usuario? usuario = null)
    {
        _usuario = usuario;
        InitializeComponent();

        int horasAsignadas = _usuario?.HorasTurno > 0 ? _usuario.HorasTurno : 9;
        LblJornadaInfo.Text = $"⏱️ Jornada configurada: {horasAsignadas} hrs de turno";
    }

    private async void OnIniciarTurnoClicked(object? sender, EventArgs e)
    {
        LblErrorModal.IsVisible = false;
        LblErrorModal.Text = string.Empty;

        string textoLimpio = (TxtMontoInicial.Text ?? string.Empty)
            .Replace("$", string.Empty)
            .Replace(".", string.Empty)
            .Replace(",", string.Empty)
            .Replace(" ", string.Empty)
            .Trim();

        if (!int.TryParse(textoLimpio, NumberStyles.Integer, CultureInfo.InvariantCulture, out int monto) || monto < 0)
        {
            LblErrorModal.Text = "Ingresa un monto inicial entero válido (0 o mayor).";
            LblErrorModal.IsVisible = true;
            return;
        }

        _resultadoTcs.TrySetResult(monto);
        await Navigation.PopModalAsync();
    }

    private async void OnCancelarClicked(object? sender, EventArgs e)
    {
        _resultadoTcs.TrySetResult(null);
        await Navigation.PopModalAsync();
    }
}