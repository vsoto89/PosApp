using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using SistemaPOS.Core.Helpers;
using SistemaPOS.Core.Models;
using SistemaPOS.Core.Services;

namespace SistemaPOS.Maui.Modals;

public sealed record ResultadoNotaCredito(
    int CodRef,
    string RazonRef,
    int MontoCorreccionBruto,
    bool DevolverStock,
    List<ItemDevolucionNotaCredito>? ItemsDevolucion);

public sealed class ItemDevolucionVm : INotifyPropertyChanged
{
    public required VentaDetalle Origen { get; init; }
    public int MaxDisponible { get; init; }
    private int _cantidadDevolver;

    public bool EsPesable => string.Equals(Origen.Unidad, "gr", StringComparison.OrdinalIgnoreCase);

    public int CantidadDevolver
    {
        get => _cantidadDevolver;
        set
        {
            if (_cantidadDevolver == value)
                return;
            _cantidadDevolver = Math.Clamp(value, 0, MaxDisponible);
            OnPropertyChanged();
            OnPropertyChanged(nameof(CantidadTexto));
            OnPropertyChanged(nameof(SubtotalDevolucion));
            OnPropertyChanged(nameof(SubtotalTexto));
        }
    }

    public string NombreProducto => Origen.NombreProducto;

    public string InfoComprado => EsPesable
        ? $"Comprado: {Origen.Cantidad}g • Disp: {MaxDisponible}g"
        : (MaxDisponible < Origen.Cantidad
            ? $"Comprado: {Origen.Cantidad} un. • Disp: {MaxDisponible} un."
            : $"Comprado: {Origen.Cantidad} un. • {MonedaHelper.Formatear(Origen.SubTotal, conSigno: true)}");

    public string CantidadTexto => EsPesable
        ? $"{CantidadDevolver}g"
        : CantidadDevolver.ToString();

    public int SubtotalDevolucion
    {
        get
        {
            if (CantidadDevolver <= 0 || Origen.Cantidad <= 0)
                return 0;
            if (CantidadDevolver == Origen.Cantidad)
                return Origen.SubTotal;

            decimal unitario = (decimal)Origen.SubTotal / Origen.Cantidad;
            return (int)Math.Round(unitario * CantidadDevolver, MidpointRounding.AwayFromZero);
        }
    }

    public string SubtotalTexto => MonedaHelper.Formatear(SubtotalDevolucion, conSigno: true);

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? nombre = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nombre));
}

public partial class NotaCreditoModal : ContentPage
{
    private readonly Venta _origen;
    private readonly int _tipoDocumentoNota;
    private readonly SaldoNotaCreditoInfo? _saldo;
    private readonly ObservableCollection<ItemDevolucionVm> _itemsDevolucion = [];
    private readonly TaskCompletionSource<ResultadoNotaCredito?> _tcs = new();
    private bool _formateandoMonto;
    private bool _modoPorProductos;

    public NotaCreditoModal(
        Venta documentoOrigen,
        int tipoDocumentoNota = 61,
        IReadOnlyList<VentaDetalle>? detallesOrigen = null,
        SaldoNotaCreditoInfo? saldo = null)
    {
        _origen = documentoOrigen;
        _tipoDocumentoNota = tipoDocumentoNota;
        _saldo = saldo;
        InitializeComponent();

        bool esNotaDebito = _tipoDocumentoNota == 56;
        LblTituloModal.Text = esNotaDebito
            ? "Generar Nota de Débito (DTE 56)"
            : "Generar Nota de Crédito (DTE 61)";
        BtnConfirmar.Text = esNotaDebito
            ? "Emitir Nota de Débito"
            : "Emitir Nota de Crédito";
        BtnConfirmar.BackgroundColor = esNotaDebito
            ? Color.FromArgb("#2563EB")
            : Color.FromArgb("#D97706");
        LblMontoCorreccion.Text = esNotaDebito
            ? "Monto adicional / a cobrar (Bruto CLP)"
            : "Monto a descontar / corregir (Bruto CLP)";

        LblDocReferencia.Text = $"Referencia: {documentoOrigen.Documento} N° {documentoOrigen.NroDTE}";
        LblClienteOrigen.Text = string.IsNullOrWhiteSpace(documentoOrigen.ClienteRut)
            ? $"Cliente: {documentoOrigen.ClienteNombre}"
            : $"Cliente: {documentoOrigen.ClienteNombre} ({documentoOrigen.ClienteRut})";
        LblTotalOrigen.Text = _saldo is not null && !esNotaDebito
            ? $"Disp: {MonedaHelper.Formatear(_saldo.SaldoDisponible, conSigno: true)}"
            : MonedaHelper.Formatear(documentoOrigen.Total, conSigno: true);
        LblFechaOrigen.Text = _saldo is not null && !esNotaDebito && _saldo.MontoYaAcreditado > 0
            ? $"Total doc: {MonedaHelper.Formatear(documentoOrigen.Total, conSigno: true)} • Ya acreditado: {MonedaHelper.Formatear(_saldo.MontoYaAcreditado, conSigno: true)}"
            : $"Emitido: {documentoOrigen.FecDoc:dd/MM/yyyy HH:mm}  •  Vendedor: {documentoOrigen.Vendedor}";

        if (detallesOrigen is not null)
        {
            foreach (var d in detallesOrigen)
            {
                int yaDev = _saldo?.CantidadesYaDevueltas.GetValueOrDefault(d.ProductoID, 0) ?? 0;
                int disp = Math.Max(0, d.Cantidad - yaDev);
                _itemsDevolucion.Add(new ItemDevolucionVm { Origen = d, MaxDisponible = disp });
            }
        }
        CvProductosDevolucion.ItemsSource = _itemsDevolucion;

        PkrCodRef.ItemsSource = new List<string>
        {
            "1 - Anula Documento de Referencia",
            "2 - Corrige Texto del Documento",
            "3 - Corrige Montos del Documento"
        };
        PkrCodRef.SelectedIndex = (_saldo is not null && !esNotaDebito && _saldo.MontoYaAcreditado > 0) ? 2 : 0;
        PanelDevolverStock.IsVisible = !esNotaDebito && PkrCodRef.SelectedIndex == 0;
        TxtRazonRef.Text = PkrCodRef.SelectedIndex == 2
            ? "Corrección de monto / devolución parcial"
            : "Anulación de documento";
        ActualizarEstilosModoNC3();
    }

    public Task<ResultadoNotaCredito?> EsperarResultadoAsync() => _tcs.Task;

    protected override bool OnBackButtonPressed()
    {
        _tcs.TrySetResult(null);
        return base.OnBackButtonPressed();
    }

    private void OnCodRefChanged(object? sender, EventArgs e)
    {
        int codRef = PkrCodRef.SelectedIndex + 1;
        bool esNc3 = _tipoDocumentoNota == 61 && codRef == 3;

        PanelSelectorModoNC3.IsVisible = esNc3 && _itemsDevolucion.Count > 0;
        if (!esNc3)
            _modoPorProductos = false;

        ActualizarVisibilidadPanelesCodRef(codRef);
        LblError.IsVisible = false;

        if (codRef == 1 && string.IsNullOrWhiteSpace(TxtRazonRef.Text))
            TxtRazonRef.Text = "Anulación de documento";
        else if (codRef == 2 && TxtRazonRef.Text == "Anulación de documento")
            TxtRazonRef.Text = "Corrección de datos del documento";
        else if (codRef == 3 && TxtRazonRef.Text == "Anulación de documento")
            TxtRazonRef.Text = "Corrección de monto / devolución parcial";
    }

    private void ActualizarVisibilidadPanelesCodRef(int codRef)
    {
        bool esNc3 = _tipoDocumentoNota == 61 && codRef == 3;
        PanelDevolucionProductos.IsVisible = esNc3 && _modoPorProductos;
        PanelMontoCorreccion.IsVisible = codRef == 3 && (!esNc3 || !_modoPorProductos);
        PanelDevolverStock.IsVisible = _tipoDocumentoNota == 61 && (codRef == 1 || (esNc3 && _modoPorProductos));
    }

    private void OnModoMontoClicked(object? sender, EventArgs e)
    {
        _modoPorProductos = false;
        ActualizarEstilosModoNC3();
        ActualizarVisibilidadPanelesCodRef(3);
    }

    private void OnModoProductosClicked(object? sender, EventArgs e)
    {
        _modoPorProductos = true;
        ActualizarEstilosModoNC3();
        ActualizarVisibilidadPanelesCodRef(3);
        ActualizarTotalDevolucionProductos();
    }

    private void ActualizarEstilosModoNC3()
    {
        if (_modoPorProductos)
        {
            BtnModoProductos.BackgroundColor = Color.FromArgb("#D97706");
            BtnModoProductos.TextColor = Colors.White;
            BtnModoMonto.BackgroundColor = Color.FromArgb("#E2E8F0");
            BtnModoMonto.TextColor = Color.FromArgb("#475569");
        }
        else
        {
            BtnModoMonto.BackgroundColor = Color.FromArgb("#D97706");
            BtnModoMonto.TextColor = Colors.White;
            BtnModoProductos.BackgroundColor = Color.FromArgb("#E2E8F0");
            BtnModoProductos.TextColor = Color.FromArgb("#475569");
        }
    }

    private void OnRestarDevolucionClicked(object? sender, EventArgs e)
    {
        if (sender is Button { BindingContext: ItemDevolucionVm item })
        {
            int paso = item.EsPesable ? Math.Min(100, item.CantidadDevolver) : 1;
            item.CantidadDevolver = Math.Max(0, item.CantidadDevolver - paso);
            ActualizarTotalDevolucionProductos();
        }
    }

    private void OnSumarDevolucionClicked(object? sender, EventArgs e)
    {
        if (sender is Button { BindingContext: ItemDevolucionVm item })
        {
            int paso = item.EsPesable ? Math.Min(100, item.MaxDisponible - item.CantidadDevolver) : 1;
            item.CantidadDevolver = Math.Min(item.MaxDisponible, item.CantidadDevolver + paso);
            ActualizarTotalDevolucionProductos();
        }
    }

    private void ActualizarTotalDevolucionProductos()
    {
        int total = _itemsDevolucion.Sum(i => i.SubtotalDevolucion);
        LblTotalDevolucionProductos.Text = MonedaHelper.Formatear(total, conSigno: true);
    }

    private void OnMontoChanged(object? sender, TextChangedEventArgs e)
    {
        if (_formateandoMonto)
            return;

        _formateandoMonto = true;
        try
        {
            TxtMontoCorreccion.Text = MonedaHelper.FormatearEntrada(e.NewTextValue, permitirVacio: true);
            TxtMontoCorreccion.CursorPosition = TxtMontoCorreccion.Text?.Length ?? 0;
        }
        finally
        {
            _formateandoMonto = false;
        }
    }

    private async void OnCancelarClicked(object? sender, EventArgs e)
    {
        _tcs.TrySetResult(null);
        await Navigation.PopModalAsync();
    }

    private async void OnConfirmarClicked(object? sender, EventArgs e)
    {
        LblError.IsVisible = false;
        int codRef = PkrCodRef.SelectedIndex + 1;
        if (codRef is not (1 or 2 or 3))
            codRef = 1;

        string razon = TxtRazonRef.Text?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(razon))
        {
            LblError.Text = "Debes ingresar una razón u observación para el documento.";
            LblError.IsVisible = true;
            return;
        }

        int montoCorreccion = 0;
        List<ItemDevolucionNotaCredito>? itemsSeleccionados = null;
        int maxSaldoNc = _saldo?.SaldoDisponible ?? _origen.Total;

        if (_tipoDocumentoNota == 61 && codRef == 1 && (_saldo?.MontoYaAcreditado ?? 0) > 0)
        {
            LblError.Text = $"Este documento ya tiene Notas de Crédito previas. Usa la opción 3 por el saldo disponible ({MonedaHelper.Formatear(maxSaldoNc, conSigno: true)}).";
            LblError.IsVisible = true;
            return;
        }

        if (codRef == 3)
        {
            if (_tipoDocumentoNota == 61 && _modoPorProductos)
            {
                itemsSeleccionados = _itemsDevolucion
                    .Where(i => i.CantidadDevolver > 0)
                    .Select(i => new ItemDevolucionNotaCredito(
                        i.Origen.ProductoID,
                        i.Origen.NombreProducto,
                        i.CantidadDevolver,
                        i.Origen.PrecioUnitario,
                        i.SubtotalDevolucion,
                        i.Origen.Unidad))
                    .ToList();

                if (itemsSeleccionados.Count == 0)
                {
                    LblError.Text = "Selecciona al menos un producto a devolver.";
                    LblError.IsVisible = true;
                    return;
                }

                montoCorreccion = itemsSeleccionados.Sum(i => i.SubTotal);
                if (montoCorreccion > maxSaldoNc)
                {
                    LblError.Text = $"El total devuelto supera el saldo disponible ({MonedaHelper.Formatear(maxSaldoNc, conSigno: true)}).";
                    LblError.IsVisible = true;
                    return;
                }
            }
            else
            {
                montoCorreccion = MonedaHelper.LimpiarEntero(TxtMontoCorreccion.Text);
                if (montoCorreccion <= 0)
                {
                    LblError.Text = "El monto debe ser mayor a $0.";
                    LblError.IsVisible = true;
                    return;
                }

                if (_tipoDocumentoNota == 61 && montoCorreccion > maxSaldoNc)
                {
                    LblError.Text = $"El monto debe ser menor o igual al saldo disponible ({MonedaHelper.Formatear(maxSaldoNc, conSigno: true)}).";
                    LblError.IsVisible = true;
                    return;
                }
            }
        }

        bool devolverStock = _tipoDocumentoNota == 61 && (codRef == 1 || (codRef == 3 && _modoPorProductos)) && SwDevolverStock.IsToggled;

        _tcs.TrySetResult(new ResultadoNotaCredito(
            codRef,
            razon,
            montoCorreccion,
            devolverStock,
            itemsSeleccionados));

        await Navigation.PopModalAsync();
    }
}
