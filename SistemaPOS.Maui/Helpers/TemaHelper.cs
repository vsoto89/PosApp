using Microsoft.Maui.Storage;

namespace SistemaPOS.Maui.Helpers;

public enum ModoTemaApp
{
    Sistema,
    Claro,
    Oscuro
}

public static class TemaHelper
{
    private const string PrefTemaApp = "Preferencias_TemaApp";
    private const string PrefModoOscuroLegacy = "Preferencias_ModoOscuro";

    public static ModoTemaApp ObtenerTemaGuardado()
    {
        string valor = Preferences.Default.Get(PrefTemaApp, string.Empty);
        if (!string.IsNullOrWhiteSpace(valor) && Enum.TryParse<ModoTemaApp>(valor, out var modo))
            return modo;

        if (Preferences.Default.ContainsKey(PrefModoOscuroLegacy))
        {
            bool oscuro = Preferences.Default.Get(PrefModoOscuroLegacy, false);
            return oscuro ? ModoTemaApp.Oscuro : ModoTemaApp.Claro;
        }

        return ModoTemaApp.Sistema;
    }

    public static void AplicarYGuardar(ModoTemaApp modo)
    {
        Preferences.Default.Set(PrefTemaApp, modo.ToString());

        if (Application.Current is null)
            return;

        Application.Current.UserAppTheme = modo switch
        {
            ModoTemaApp.Claro => AppTheme.Light,
            ModoTemaApp.Oscuro => AppTheme.Dark,
            _ => AppTheme.Unspecified
        };
    }

    public static void ActualizarBotones(
        ModoTemaApp activo,
        Button btnSistema,
        Button btnClaro,
        Button btnOscuro,
        bool esBarraLateral)
    {
        AplicarEstiloBoton(btnSistema, activo == ModoTemaApp.Sistema, esBarraLateral);
        AplicarEstiloBoton(btnClaro, activo == ModoTemaApp.Claro, esBarraLateral);
        AplicarEstiloBoton(btnOscuro, activo == ModoTemaApp.Oscuro, esBarraLateral);
    }

    private static void AplicarEstiloBoton(Button btn, bool seleccionado, bool esBarraLateral)
    {
        if (seleccionado)
        {
            btn.BackgroundColor = esBarraLateral
                ? Color.FromArgb("#3B82F6")
                : Color.FromArgb("#2563EB");
            btn.TextColor = Colors.White;
            return;
        }

        btn.BackgroundColor = Colors.Transparent;

        if (esBarraLateral)
        {
            btn.TextColor = Color.FromArgb("#C7D2FE");
        }
        else
        {
            btn.SetAppThemeColor(
                Button.TextColorProperty,
                Color.FromArgb("#475569"),
                Color.FromArgb("#CBD5E1"));
        }
    }
}
