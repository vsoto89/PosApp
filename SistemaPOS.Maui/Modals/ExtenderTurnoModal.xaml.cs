using Microsoft.EntityFrameworkCore;
using SistemaPOS.Core.Data;
using SistemaPOS.Core.Models;
using SistemaPOS.Core.Services;

namespace SistemaPOS.Maui.Modals;

public partial class ExtenderTurnoModal : ContentPage
{
    private readonly CajaTurno _turno;
    private readonly IServiceProvider? _services;
    private readonly TaskCompletionSource<bool> _resultadoTcs = new();
    private const string IconoOjoAbierto = "\uE7B3";
    private const string IconoOjoCerrado = "\uED1A";

    public Task<bool> ResultadoAsync => _resultadoTcs.Task;

    public ExtenderTurnoModal(CajaTurno turno)
    {
        _turno = turno;
        _services = Application.Current?.Handler?.MauiContext?.Services
            ?? IPlatformApplication.Current?.Services;

        InitializeComponent();
        PkrHorasExtra.SelectedIndex = 1; // 2 Horas por defecto
        LblInfoTurno.Text = $"Turno #{_turno.CajaTurnoID} ({_turno.Usuario}) — Límite: {_turno.FechaLimite:dd/MM/yyyy HH:mm}";
    }
    private void OnToggleClaveClicked(object? sender, EventArgs e)
    {
        TxtClaveAdmin.IsPassword = !TxtClaveAdmin.IsPassword;
        BtnToggleClave.Text = TxtClaveAdmin.IsPassword ? IconoOjoAbierto : IconoOjoCerrado;
        BtnToggleClave.TextColor = TxtClaveAdmin.IsPassword
            ? Color.FromArgb("#475569")
            : Color.FromArgb("#2563EB");
    }

    /*private static void AbrirPicker(Picker picker)
    {
    #if WINDOWS
        if (picker.Handler?.PlatformView is Microsoft.UI.Xaml.Controls.ComboBox comboBox)
        {
            comboBox.IsDropDownOpen = true;
            return;
        }
    #endif
        picker.Focus();
    }

    private void OnAbrirHorasExtraClicked(object? sender, EventArgs e)
    {
        AbrirPicker(PkrHorasExtra);
    }*/

    private async void OnConcederExtensionClicked(object? sender, EventArgs e)
    {
        LblErrorExtension.IsVisible = false;
        LblErrorExtension.Text = string.Empty;

        string admin = (TxtUsuarioAdmin.Text ?? string.Empty).Trim();
        string clave = TxtClaveAdmin.Text ?? string.Empty;

        if (string.IsNullOrWhiteSpace(admin) || string.IsNullOrWhiteSpace(clave))
        {
            MostrarError("Ingresa usuario y contraseña de un Administrador.");
            return;
        }

        if (_services is null)
        {
            MostrarError("No se pudo acceder a los servicios de aplicación.");
            return;
        }

        try
        {
            using var scope = _services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var cajaService = scope.ServiceProvider.GetRequiredService<CajaService>();

            bool esAdminValido = await db.Usuarios
                .AsNoTracking()
                .AnyAsync(u => u.NombreUsuario.ToLower() == admin.ToLower()
                            && u.Clave == clave
                            && u.Rol == "Administrador");

            if (!esAdminValido)
            {
                MostrarError("Credenciales inválidas o sin rol de Administrador.");
                return;
            }

            int horasExtras = PkrHorasExtra.SelectedIndex >= 0 ? PkrHorasExtra.SelectedIndex + 1 : 2;
            bool extendido = await cajaService.ExtenderTurnoAsync(_turno.CajaTurnoID, horasExtras, admin);

            if (!extendido)
            {
                MostrarError("No se pudo extender el turno (verifique que siga abierto).");
                return;
            }

            _resultadoTcs.TrySetResult(true);
            await Navigation.PopModalAsync();
        }
        catch (Exception ex)
        {
            MostrarError($"Error al extender turno: {ex.Message}");
        }
    }

    private async void OnCancelarClicked(object? sender, EventArgs e)
    {
        _resultadoTcs.TrySetResult(false);
        await Navigation.PopModalAsync();
    }

    private void MostrarError(string mensaje)
    {
        LblErrorExtension.Text = mensaje;
        LblErrorExtension.IsVisible = true;
    }
}