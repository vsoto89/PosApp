using Microsoft.Maui.Storage;
using SistemaPOS.Core.Services;

namespace SistemaPOS.Maui.Pages;

public partial class LoginPage : ContentPage
{
    private const string PrefUsuarioRecordado = "pos_login_usuario";
    private const string PrefRecordarme = "pos_login_recordarme";
    private const string PrefAbrirMaximizado = "pos_login_maximizado";
    private const string PrefRutaBanner = "pos_login_banner_path";
    private const string BannerPorDefecto = "login_banner.png";

    public LoginPage()
    {
        InitializeComponent();
        CargarPreferenciasIniciales();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        CargarBanner();
    }

    private void CargarPreferenciasIniciales()
    {
        bool recordarme = Preferences.Default.Get(PrefRecordarme, false);
        ChkRecordarme.IsChecked = recordarme;

        if (recordarme)
        {
            TxtUsuario.Text = Preferences.Default.Get(PrefUsuarioRecordado, string.Empty);
        }

        ChkMaximizado.IsChecked = Preferences.Default.Get(PrefAbrirMaximizado, false);
    }

    private void CargarBanner()
    {
        string rutaPersonalizada = Preferences.Default.Get(PrefRutaBanner, string.Empty);

        if (!string.IsNullOrWhiteSpace(rutaPersonalizada) && File.Exists(rutaPersonalizada))
        {
            BannerImage.Source = ImageSource.FromFile(rutaPersonalizada);
        }
        else
        {
            BannerImage.Source = BannerPorDefecto;
        }
    }

    private void OnToggleClaveClicked(object? sender, EventArgs e)
    {
        TxtClave.IsPassword = !TxtClave.IsPassword;
        BtnToggleClave.Text = TxtClave.IsPassword ? "👁" : "🙈";
    }

    private async void OnOlvideClaveTapped(object? sender, EventArgs e)
    {
        await DisplayAlertAsync(
            "Recuperación de acceso",
            "Contacta a un administrador del sistema para restablecer o verificar tus credenciales.",
            "Entendido");
    }

    private async void OnIniciarSesionClicked(object? sender, EventArgs e)
    {
        LblMensaje.IsVisible = false;
        LblMensaje.Text = string.Empty;

        string usuario = (TxtUsuario.Text ?? string.Empty).Trim();
        string clave = TxtClave.Text ?? string.Empty;

        if (string.IsNullOrWhiteSpace(usuario))
        {
            MostrarError("Debes ingresar tu nombre de usuario.");
            TxtUsuario.Focus();
            return;
        }

        if (string.IsNullOrWhiteSpace(clave))
        {
            MostrarError("Debes ingresar tu contraseña.");
            TxtClave.Focus();
            return;
        }

        Preferences.Default.Set(PrefRecordarme, ChkRecordarme.IsChecked);
        Preferences.Default.Set(PrefAbrirMaximizado, ChkMaximizado.IsChecked);

        if (ChkRecordarme.IsChecked)
        {
            Preferences.Default.Set(PrefUsuarioRecordado, usuario);
        }
        else
        {
            Preferences.Default.Remove(PrefUsuarioRecordado);
        }

        var services = Application.Current?.Handler?.MauiContext?.Services
            ?? IPlatformApplication.Current?.Services;

        if (services is null)
        {
            MostrarError("No se pudo acceder al contenedor de servicios de la aplicación.");
            return;
        }

        try
        {
            BtnIniciarSesion.IsEnabled = false;

            using var scope = services.CreateScope();
            var usuarioService = scope.ServiceProvider.GetRequiredService<UsuarioService>();

            var resultado = await usuarioService.AutenticarAsync(usuario, clave);

            if (!resultado.Exitoso || resultado.Usuario is null)
            {
                MostrarError(resultado.Mensaje);
                return;
            }

            await DisplayAlertAsync(
                "Acceso concedido",
                $"{resultado.Mensaje}\nRol: {resultado.Usuario.Rol} | Horas turno: {resultado.Usuario.HorasTurno}",
                "Continuar");
        }
        catch (Exception ex)
        {
            MostrarError($"Error al conectar con la base de datos: {ex.Message}");
        }
        finally
        {
            BtnIniciarSesion.IsEnabled = true;
        }
    }

    private void MostrarError(string mensaje)
    {
        LblMensaje.Text = mensaje;
        LblMensaje.IsVisible = true;
    }
}