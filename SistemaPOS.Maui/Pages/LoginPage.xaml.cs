using Microsoft.Maui.Storage;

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

    [Obsolete]
    private async void OnOlvideClaveTapped(object? sender, EventArgs e)
    {
        await DisplayAlertAsync(
            "Recuperación de acceso",
            "Contacta a un administrador del sistema para restablecer o verificar tus credenciales.",
            "Entendido");
    }

    private void OnMinimizarClicked(object? sender, EventArgs e)
    {
#if WINDOWS
        if (Window?.Handler?.PlatformView is Microsoft.UI.Xaml.Window winuiWindow)
        {
            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(winuiWindow);
            var windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(hwnd);
            var appWindow = Microsoft.UI.Windowing.AppWindow.GetFromWindowId(windowId);
            if (appWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter presenter)
            {
                presenter.Minimize();
            }
        }
#endif
    }

    private void OnCerrarClicked(object? sender, EventArgs e)
    {
        Application.Current?.Quit();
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

        // Guardar preferencias de interfaz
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

        // Validación temporal hasta conectar el modelo y servicio de Usuario contra MySQL
        await DisplayAlertAsync(
            "Vista lista",
            $"Formulario validado para '{usuario}'. El siguiente paso es conectar la autenticación real con la base de datos.",
            "Aceptar");
    }

    private void MostrarError(string mensaje)
    {
        LblMensaje.Text = mensaje;
        LblMensaje.IsVisible = true;
    }
}