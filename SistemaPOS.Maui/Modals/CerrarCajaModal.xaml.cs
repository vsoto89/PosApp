using Microsoft.EntityFrameworkCore;
using SistemaPOS.Core.Data;
using SistemaPOS.Core.Helpers;
using SistemaPOS.Core.Models;
using SistemaPOS.Core.Services;

namespace SistemaPOS.Maui.Modals;

public sealed record ResultadoCierreCaja(
    bool Cerrado,
    int EfectivoReal,
    int MontoEfectivoVentas,
    int MontoTarjetaVentas,
    int MontoTransferenciaVentas,
    int MontoCreditoComercial,
    string? Observaciones,
    string? UsuarioAdminAutorizador,
    bool CierrePorExpiracion);

public partial class CerrarCajaModal : ContentPage
{
    private static readonly int[] DenominacionesClp =
    [
        20000, 10000, 5000, 2000, 1000, 500, 100, 50, 10
    ];

    private readonly CajaTurno _turno;
    private readonly bool _turnoExpirado;
    private readonly IServiceProvider? _services;
    private readonly Dictionary<int, Entry> _entradasDenominacion = new();
    private readonly TaskCompletionSource<ResultadoCierreCaja?> _resultadoTcs = new();

    private bool _formateando;
    private bool _calculandoDenominaciones;
    private bool _esperandoObservacionPostEnvio;

    public Task<ResultadoCierreCaja?> ResultadoAsync => _resultadoTcs.Task;

    public CerrarCajaModal(CajaTurno turno)
    {
        _turno = turno;
        _turnoExpirado = turno.FechaLimite.HasValue && DateTime.Now > turno.FechaLimite.Value;
        _services = Application.Current?.Handler?.MauiContext?.Services
            ?? IPlatformApplication.Current?.Services;

        InitializeComponent();
        ConstruirFilasDenominaciones();
        ActualizarTotalDenominaciones();
        ActualizarTotalDeclaradoGeneral();

        LblTituloCierre.Text = _turnoExpirado
            ? $"Cierre de Turno Expirado #{_turno.CajaTurnoID}"
            : $"Arqueo y Cierre — Turno #{_turno.CajaTurnoID}";

        LblSubtituloTurno.Text = $"Usuario: {_turno.Usuario} | Apertura: {_turno.FechaApertura:dd/MM/yyyy HH:mm}";
        PanelAutorizacionAdmin.IsVisible = _turnoExpirado;
    }

    private void ConstruirFilasDenominaciones()
    {
        // Insertar filas antes del último hijo (LblTotalDenominaciones)
        int indiceInsercion = Math.Max(1, StackDenominaciones.Children.Count - 1);

        foreach (int denom in DenominacionesClp)
        {
            var gridFila = new Grid
            {
                ColumnDefinitions =
                [
                    new ColumnDefinition { Width = new GridLength(95) },
                    new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                    new ColumnDefinition { Width = new GridLength(105) }
                ],
                ColumnSpacing = 6
            };

            string etiquetaTipo = denom >= 1000 ? "Billete" : "Moneda";
            var lblDenom = new Label
            {
                Text = $"{etiquetaTipo} {MonedaHelper.Formatear(denom, conSigno: true)}",
                FontSize = 11,
                FontAttributes = FontAttributes.Bold,
                VerticalOptions = LayoutOptions.Center
            };
            lblDenom.SetAppThemeColor(Label.TextColorProperty, Color.FromArgb("#334155"), Color.FromArgb("#94A3B8"));

            var entryCant = new Entry
            {
                Placeholder = "Cant.",
                Text = string.Empty,
                FontSize = 12,
                Keyboard = Keyboard.Numeric
            };
            entryCant.SetAppThemeColor(Entry.BackgroundColorProperty, Colors.White, Color.FromArgb("#1E293B"));
            entryCant.SetAppThemeColor(Entry.TextColorProperty, Color.FromArgb("#0F172A"), Color.FromArgb("#F1F5F9"));
            entryCant.SetAppThemeColor(Entry.PlaceholderColorProperty, Color.FromArgb("#94A3B8"), Color.FromArgb("#64748B"));

            var lblSubtotal = new Label
            {
                Text = "$ 0",
                FontSize = 11,
                FontAttributes = FontAttributes.Bold,
                HorizontalOptions = LayoutOptions.End,
                VerticalOptions = LayoutOptions.Center
            };
            lblSubtotal.SetAppThemeColor(Label.TextColorProperty, Color.FromArgb("#0F172A"), Color.FromArgb("#F1F5F9"));

            entryCant.TextChanged += (_, _) => RecalcularDesdeDenominaciones(lblSubtotal, denom);
            _entradasDenominacion[denom] = entryCant;

            gridFila.Add(lblDenom, 0, 0);
            gridFila.Add(entryCant, 1, 0);
            gridFila.Add(lblSubtotal, 2, 0);

            StackDenominaciones.Children.Insert(indiceInsercion++, gridFila);
        }
    }

    private int ObtenerTotalEfectivoContado()
    {
        int totalGeneral = 0;
        foreach (var par in _entradasDenominacion)
        {
            int cant = Math.Max(0, MonedaHelper.LimpiarEntero(par.Value.Text));
            totalGeneral += cant * par.Key;
        }

        return totalGeneral;
    }

    private void ActualizarTotalDeclaradoGeneral()
    {
        if (LblTotalDeclaradoGeneral is null)
        {
            return;
        }

        int efectivo = ObtenerTotalEfectivoContado();
        int tarjetas = MonedaHelper.LimpiarEntero(TxtTarjetas?.Text);
        int transferencias = MonedaHelper.LimpiarEntero(TxtTransferencias?.Text);
        int creditoComercial = MonedaHelper.LimpiarEntero(TxtCreditoComercial?.Text);

        int totalGeneral = efectivo + tarjetas + transferencias + creditoComercial;
        LblTotalDeclaradoGeneral.Text = MonedaHelper.Formatear(totalGeneral, conSigno: true);
    }

    private void ActualizarTotalDenominaciones()
    {
        int totalGeneral = ObtenerTotalEfectivoContado();
        LblTotalDenominaciones.Text = $"Total efectivo contado: {MonedaHelper.Formatear(totalGeneral, conSigno: true)}";
        ActualizarTotalDeclaradoGeneral();
    }

    private void RecalcularDesdeDenominaciones(Label lblSubtotalFila, int denom)
    {
        if (_calculandoDenominaciones)
        {
            return;
        }

        _calculandoDenominaciones = true;
        try
        {
            var entryFila = _entradasDenominacion[denom];
            string textoActual = entryFila.Text ?? string.Empty;
            string soloDigitos = new string(textoActual.Where(char.IsDigit).ToArray());

            if (textoActual != soloDigitos)
            {
                entryFila.Text = soloDigitos;
                entryFila.Dispatcher.Dispatch(() =>
                {
                    entryFila.CursorPosition = soloDigitos.Length;
                    entryFila.SelectionLength = 0;
                });
            }

            int cantidad = string.IsNullOrEmpty(soloDigitos)
                ? 0
                : Math.Max(0, MonedaHelper.LimpiarEntero(soloDigitos));

            int subtotalFila = cantidad * denom;
            lblSubtotalFila.Text = MonedaHelper.Formatear(subtotalFila, conSigno: true);

            ActualizarTotalDenominaciones();
        }
        finally
        {
            _calculandoDenominaciones = false;
        }
    }

    private void OnMontoFormateadoTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (_formateando || sender is not Entry entry)
        {
            return;
        }

        _formateando = true;
        try
        {
            string actual = entry.Text ?? string.Empty;
            if (string.IsNullOrWhiteSpace(actual))
            {
                if (entry.Text != string.Empty)
                {
                    entry.Text = string.Empty;
                }
                ActualizarTotalDeclaradoGeneral();
                return;
            }

            int valor = Math.Max(0, MonedaHelper.LimpiarEntero(actual));
            string formateado = MonedaHelper.Formatear(valor, conSigno: false);

            if (entry.Text != formateado)
            {
                entry.Text = formateado;
                entry.Dispatcher.Dispatch(() =>
                {
                    entry.CursorPosition = formateado.Length;
                    entry.SelectionLength = 0;
                });
            }

            ActualizarTotalDeclaradoGeneral();
        }
        finally
        {
            _formateando = false;
        }
    }

    private async void OnEnviarCierreClicked(object? sender, EventArgs e)
    {
        LblErrorCierre.IsVisible = false;
        LblErrorCierre.Text = string.Empty;

        int efectivoReal = ObtenerTotalEfectivoContado();
        int tarjetas = MonedaHelper.LimpiarEntero(TxtTarjetas.Text);
        int transferencias = MonedaHelper.LimpiarEntero(TxtTransferencias.Text);
        int creditoComercial = MonedaHelper.LimpiarEntero(TxtCreditoComercial.Text);

        if (efectivoReal < 0 || tarjetas < 0 || transferencias < 0 || creditoComercial < 0)
        {
            MostrarError("Los montos ingresados no pueden ser negativos.");
            return;
        }

        string? adminAutorizador = null;
        if (_turnoExpirado)
        {
            string usuarioAdmin = (TxtAdminCierreUsuario.Text ?? string.Empty).Trim();
            string claveAdmin = TxtAdminCierreClave.Text ?? string.Empty;

            if (string.IsNullOrWhiteSpace(usuarioAdmin) || string.IsNullOrWhiteSpace(claveAdmin))
            {
                MostrarError("El turno ha expirado: ingresa usuario y contraseña de un Administrador para cerrar.");
                return;
            }

            if (_services is null)
            {
                MostrarError("No se pudo acceder a los servicios de base de datos.");
                return;
            }

            using var scope = _services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            bool adminValido = await db.Usuarios
                .AsNoTracking()
                .AnyAsync(u => u.NombreUsuario.ToLower() == usuarioAdmin.ToLower()
                            && u.Clave == claveAdmin
                            && u.Rol == "Administrador");

            if (!adminValido)
            {
                MostrarError("Credenciales inválidas o el usuario no tiene rol Administrador.");
                return;
            }

            adminAutorizador = usuarioAdmin;
        }

        // Comparación interna tras enviar el monto (sin mostrar el monto esperado antes de enviar)
        int ventasEfectivoSistema = _turno.MontoEfectivoVentas;
        int esperadoEfectivo = _turno.MontoInicial + ventasEfectivoSistema;
        bool hayDescuadre = efectivoReal != esperadoEfectivo;

        if (hayDescuadre && !_esperandoObservacionPostEnvio)
        {
            _esperandoObservacionPostEnvio = true;
            PanelObservacionDescuadre.IsVisible = true;
            BtnEnviarCierre.Text = "Confirmar Cierre con Observación";
            EdtObservacionDescuadre.Focus();
            return;
        }

        string observacion = (EdtObservacionDescuadre.Text ?? string.Empty).Trim();
        if (hayDescuadre && string.IsNullOrWhiteSpace(observacion))
        {
            MostrarError("Debes ingresar una observación para registrar la diferencia del cierre.");
            return;
        }

        var resultado = new ResultadoCierreCaja(
            Cerrado: true,
            EfectivoReal: efectivoReal,
            MontoEfectivoVentas: _turno.MontoEfectivoVentas,
            MontoTarjetaVentas: tarjetas,
            MontoTransferenciaVentas: transferencias,
            MontoCreditoComercial: creditoComercial,
            Observaciones: string.IsNullOrWhiteSpace(observacion) ? null : observacion,
            UsuarioAdminAutorizador: adminAutorizador,
            CierrePorExpiracion: _turnoExpirado);

        _resultadoTcs.TrySetResult(resultado);
        await Navigation.PopModalAsync();
    }

    private async void OnCancelarClicked(object? sender, EventArgs e)
    {
        _resultadoTcs.TrySetResult(null);
        await Navigation.PopModalAsync();
    }

    private void MostrarError(string mensaje)
    {
        LblErrorCierre.Text = mensaje;
        LblErrorCierre.IsVisible = true;
    }
}