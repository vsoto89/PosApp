using Microsoft.Maui.Storage;
using SistemaPOS.Core.Services;

namespace SistemaPOS.Maui.Pages;

public partial class LoginPage : ContentPage
{
    private const string PrefModoOscuro = "Preferencias_ModoOscuro";
    private const string PrefUsuarioRecordado = "pos_login_usuario";
    private const string PrefRecordarme = "pos_login_recordarme";
    private const string PrefAbrirMaximizado = "pos_login_maximizado";
    private const string PrefRutaBanner = "pos_login_banner_path";
    private const string BannerPorDefecto = "login_banner.png";

    private const string IconoOjoAbierto = "\uE7B3";
    private const string IconoOjoCerrado = "\uED1A";

    private bool _autenticando;

    public LoginPage()
    {
        InitializeComponent();
        CargarPreferenciasIniciales();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        CargarPreferenciaTema();
        CargarBanner();
        EnfocarCampoInicial();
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
        CargarPreferenciaTema();
    }

    private void CargarPreferenciaTema()
    {
        bool esModoOscuro = Preferences.Default.Get(PrefModoOscuro, false);

        SwModoOscuroLogin.Toggled -= OnModoOscuroToggled;
        SwModoOscuroLogin.IsToggled = esModoOscuro;
        SwModoOscuroLogin.Toggled += OnModoOscuroToggled;

        if (Application.Current is not null)
        {
            Application.Current.UserAppTheme = esModoOscuro ? AppTheme.Dark : AppTheme.Light;
        }
    }

    private void OnModoOscuroToggled(object? sender, ToggledEventArgs e)
    {
        bool esModoOscuro = e.Value;
        Preferences.Default.Set(PrefModoOscuro, esModoOscuro);

        if (Application.Current is not null)
        {
            Application.Current.UserAppTheme = esModoOscuro ? AppTheme.Dark : AppTheme.Light;
        }
    }

    private void EnfocarCampoInicial()
    {
        Dispatcher.Dispatch(async () =>
        {
            await Task.Delay(80);
            if (ChkRecordarme.IsChecked && !string.IsNullOrWhiteSpace(TxtUsuario.Text))
            {
                TxtClave.Focus();
            }
            else
            {
                TxtUsuario.Focus();
            }
        });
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

    private void OnUsuarioCompleted(object? sender, EventArgs e)
    {
        TxtClave.Focus();
    }

    private void OnToggleClaveClicked(object? sender, EventArgs e)
    {
        TxtClave.IsPassword = !TxtClave.IsPassword;
        BtnToggleClave.Text = TxtClave.IsPassword ? IconoOjoAbierto : IconoOjoCerrado;
    }

    private void OnToggleRecordarmeTapped(object? sender, TappedEventArgs e)
    {
        if (!_autenticando)
        {
            ChkRecordarme.IsChecked = !ChkRecordarme.IsChecked;
        }
    }

    private void OnToggleMaximizadoTapped(object? sender, TappedEventArgs e)
    {
        if (!_autenticando)
        {
            ChkMaximizado.IsChecked = !ChkMaximizado.IsChecked;
        }
    }

    private void EstablecerEstadoCarga(bool cargando)
    {
        _autenticando = cargando;
        BtnIniciarSesion.IsEnabled = !cargando;
        BtnIniciarSesion.Text = cargando ? string.Empty : "Iniciar sesión";
        BtnIniciarSesion.BackgroundColor = cargando
            ? Color.FromArgb("#1D4ED8")
            : Color.FromArgb("#2563EB");

        PanelCargandoLogin.IsVisible = cargando;
        SpinnerLogin.IsRunning = cargando;

        TxtUsuario.IsEnabled = !cargando;
        TxtClave.IsEnabled = !cargando;
        BtnToggleClave.IsEnabled = !cargando;
        ChkRecordarme.IsEnabled = !cargando;
        ChkMaximizado.IsEnabled = !cargando;
    }

    private async void OnIniciarSesionClicked(object? sender, EventArgs e)
    {
        if (_autenticando)
        {
            return;
        }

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
            EstablecerEstadoCarga(true);

            // Cede un frame al hilo de UI para que el spinner y el cambio de color se pinten antes de abrir EF/MySQL
            await Task.Yield();

            using var scope = services.CreateScope();
            var usuarioService = scope.ServiceProvider.GetRequiredService<UsuarioService>();

            var resultado = await usuarioService.AutenticarAsync(usuario, clave);

            if (!resultado.Exitoso || resultado.Usuario is null)
            {
                MostrarError(resultado.Mensaje);
                TxtClave.Text = string.Empty;
                TxtClave.Focus();
                return;
            }

            var mainShell = new MainShellPage(resultado.Usuario);
            Navigation.InsertPageBefore(mainShell, this);
            await Navigation.PopAsync();
        }
        catch (Exception ex)
        {
            MostrarError($"Error al conectar con la base de datos: {ex.Message}");
        }
        finally
        {
            EstablecerEstadoCarga(false);
        }
    }

    private void MostrarError(string mensaje)
    {
        LblMensaje.Text = mensaje;
        LblMensaje.IsVisible = true;
    }
}