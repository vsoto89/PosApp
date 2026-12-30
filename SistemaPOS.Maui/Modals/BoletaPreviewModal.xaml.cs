using SistemaPOS.Core.Helpers;
using SistemaPOS.Core.Models;
using SistemaPOS.Core.Services;
using SistemaPOS.Maui.Helpers;

namespace SistemaPOS.Maui.Modals;

public partial class BoletaPreviewModal : ContentPage
{
    private readonly ConfiguracionPos _config;
    private readonly Venta? _venta;
    private readonly IReadOnlyList<VentaDetalle> _detalles;
    private readonly CuentaPorCobrarResumen? _cuentaAbono;
    private readonly AbonoCuentaPorCobrar? _abono;

    public BoletaPreviewModal(
        ConfiguracionPos config,
        Venta venta,
        IReadOnlyList<VentaDetalle> detalles)
    {
        _config = config;
        _venta = venta;
        _detalles = detalles;
        InitializeComponent();

        CardRecibo.WidthRequest = config.AnchoTicketMm == 58 ? 310 : 390;

        bool esTicketAtencion = venta.TipoDocumento == 0;

        string titulo = string.IsNullOrWhiteSpace(config.NombreFantasia)
            ? (string.IsNullOrWhiteSpace(config.RazonSocial) ? "POS SYSTEM" : config.RazonSocial)
            : config.NombreFantasia;
        LblEmpresaNombre.Text = titulo.ToUpperInvariant();

        if (!esTicketAtencion)
        {
            if (!string.IsNullOrWhiteSpace(config.RazonSocial) && config.RazonSocial != titulo)
            {
                LblEmpresaRazon.Text = config.RazonSocial;
                LblEmpresaRazon.IsVisible = true;
            }
            if (!string.IsNullOrWhiteSpace(config.RutEmpresa))
            {
                LblEmpresaRut.Text = $"RUT: {config.RutEmpresa}";
                LblEmpresaRut.IsVisible = true;
            }
            if (!string.IsNullOrWhiteSpace(config.Giro))
            {
                LblEmpresaGiro.Text = config.Giro;
                LblEmpresaGiro.IsVisible = true;
            }
            if (!string.IsNullOrWhiteSpace(config.Direccion))
            {
                LblEmpresaDir.Text = string.IsNullOrWhiteSpace(config.ComunaCiudad)
                    ? config.Direccion
                    : $"{config.Direccion}, {config.ComunaCiudad}";
                LblEmpresaDir.IsVisible = true;
            }
            if (!string.IsNullOrWhiteSpace(config.Telefono))
            {
                LblEmpresaTel.Text = $"Tel: {config.Telefono}";
                LblEmpresaTel.IsVisible = true;
            }
        }

        bool esAbonoReserva = venta.DocReferenciaTipo == 900;
        LblDocumentoTitulo.Text = esAbonoReserva
            ? (string.Equals(venta.Estado, "Pendiente", StringComparison.OrdinalIgnoreCase)
                ? $"TICKET DE ABONO PEDIDO #{venta.DocReferenciaFolio:0000}\n(N° {venta.NroTicket:000000} - POR PAGAR EN CAJA)"
                : $"COMPROBANTE ABONO PEDIDO #{venta.DocReferenciaFolio:0000}\n(USO INTERNO - N° {venta.NroTicket:000000})")
            : (esTicketAtencion
                ? $"TICKET DE ATENCIÓN #{venta.NroTicket:000000}\n(NO VÁLIDO COMO BOLETA)"
                : (venta.NroDTE > 0
                    ? $"{venta.Documento.ToUpperInvariant()} N° {venta.NroDTE}"
                    : $"{venta.Documento.ToUpperInvariant()} #{venta.NroTicket:000000}"));
        LblDocumentoFecha.Text = venta.FecDoc.ToString("dd/MM/yyyy HH:mm");

        LblCliente.Text = $"Cliente: {venta.ClienteNombre}";
        if (config.MostrarRutEnTicket && !string.IsNullOrWhiteSpace(venta.ClienteRut))
        {
            LblClienteRut.Text = $"RUT: {venta.ClienteRut}";
            LblClienteRut.IsVisible = true;
        }
        LblVendedor.Text = $"Vendedor: {venta.Vendedor}";
        LblMedioPago.Text = $"Pago: {(string.IsNullOrWhiteSpace(venta.MedioPago) ? "-" : venta.MedioPago)}";

        foreach (var d in detalles)
        {
            string cant = string.Equals(d.Unidad, "gr", StringComparison.OrdinalIgnoreCase)
                ? (d.Cantidad >= 1000 ? $"{d.Cantidad / 1000m:0.###}Kg" : $"{d.Cantidad}g")
                : $"{d.Cantidad}x";

            var row = new Grid
            {
                ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) },
                ColumnSpacing = 8
            };
            row.Add(new Label
            {
                Text = $"{cant} {d.NombreProducto}",
                FontFamily = "Consolas",
                FontSize = 11.5,
                TextColor = Color.FromArgb("#0F172A")
            }, 0, 0);
            row.Add(new Label
            {
                Text = MonedaHelper.Formatear(d.SubTotal, conSigno: true),
                FontFamily = "Consolas",
                FontSize = 11.5,
                HorizontalTextAlignment = TextAlignment.End,
                TextColor = Color.FromArgb("#0F172A")
            }, 1, 0);

            StackItems.Children.Add(row);
        }

        if (esAbonoReserva)
        {
            int totalPedido = venta.SubTotal > 0 ? venta.SubTotal : venta.Total;
            bool pendiente = string.Equals(venta.Estado, "Pendiente", StringComparison.OrdinalIgnoreCase);
            int abonadoAcum = pendiente ? venta.Descuento + venta.Total : venta.Descuento;
            int saldoRestante = Math.Max(0, totalPedido - abonadoAcum);

            StackItems.Children.Add(new BoxView { HeightRequest = 1, Color = Color.FromArgb("#CBD5E1"), Margin = new Thickness(0, 4) });
            void AgregarResumenAbono(string etiqueta, int monto)
            {
                var g = new Grid
                {
                    ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) },
                    ColumnSpacing = 8
                };
                g.Add(new Label { Text = etiqueta, FontFamily = "Consolas", FontSize = 11.5, FontAttributes = FontAttributes.Bold, TextColor = Color.FromArgb("#0F172A") }, 0, 0);
                g.Add(new Label { Text = MonedaHelper.Formatear(monto, conSigno: true), FontFamily = "Consolas", FontSize = 11.5, FontAttributes = FontAttributes.Bold, HorizontalTextAlignment = TextAlignment.End, TextColor = Color.FromArgb("#0F172A") }, 1, 0);
                StackItems.Children.Add(g);
            }

            AgregarResumenAbono($"Total Pedido #{venta.DocReferenciaFolio:0000}", totalPedido);
            AgregarResumenAbono("Abonado Acumulado", abonadoAcum);
            AgregarResumenAbono("Saldo Pendiente", saldoRestante);
        }
        else if (venta.Descuento > 0)
        {
            LblDescuentoTit.IsVisible = true;
            LblDescuentoVal.IsVisible = true;
            LblDescuentoVal.Text = $"-{MonedaHelper.Formatear(venta.Descuento, conSigno: true)}";
        }

        LblNeto.Text = MonedaHelper.Formatear(venta.Neto, conSigno: true);
        LblIvaTit.Text = $"IVA ({config.PorcentajeIva}%)";
        LblIvaVal.Text = MonedaHelper.Formatear(venta.Iva, conSigno: true);
        LblTotal.Text = MonedaHelper.Formatear(venta.Total, conSigno: true);

        if (venta.Vuelto > 0)
        {
            LblPagaConTit.IsVisible = true;
            LblPagaConVal.IsVisible = true;
            LblPagaConVal.Text = MonedaHelper.Formatear(venta.Total + venta.Vuelto, conSigno: true);

            LblVueltoTit.IsVisible = true;
            LblVueltoVal.IsVisible = true;
            LblVueltoVal.Text = MonedaHelper.Formatear(venta.Vuelto, conSigno: true);
        }

        LblPie.Text = esAbonoReserva
            ? (string.Equals(venta.Estado, "Pendiente", StringComparison.OrdinalIgnoreCase)
                ? "Presente este ticket en CAJA para pagar el abono"
                : "Comprobante interno de abono - Conserve para retirar su pedido")
            : (esTicketAtencion
                ? "Presente este ticket en CAJA para pagar"
                : (string.IsNullOrWhiteSpace(config.MensajePieTicket)
                    ? "¡Gracias por su compra!"
                    : config.MensajePieTicket));
    }

    public BoletaPreviewModal(
        ConfiguracionPos config,
        CuentaPorCobrarResumen cuenta,
        AbonoCuentaPorCobrar abono)
    {
        _config = config;
        _detalles = [];
        _cuentaAbono = cuenta;
        _abono = abono;
        InitializeComponent();

        CardRecibo.WidthRequest = config.AnchoTicketMm == 58 ? 310 : 390;

        string titulo = string.IsNullOrWhiteSpace(config.NombreFantasia)
            ? (string.IsNullOrWhiteSpace(config.RazonSocial) ? "POS SYSTEM" : config.RazonSocial)
            : config.NombreFantasia;
        LblEmpresaNombre.Text = titulo.ToUpperInvariant();

        if (!string.IsNullOrWhiteSpace(config.RutEmpresa))
        {
            LblEmpresaRut.Text = $"RUT: {config.RutEmpresa}";
            LblEmpresaRut.IsVisible = true;
        }
        if (!string.IsNullOrWhiteSpace(config.Direccion))
        {
            LblEmpresaDir.Text = string.IsNullOrWhiteSpace(config.ComunaCiudad)
                ? config.Direccion
                : $"{config.Direccion}, {config.ComunaCiudad}";
            LblEmpresaDir.IsVisible = true;
        }

        bool pagadaTotal = cuenta.Cuenta.SaldoPendiente <= 0 ||
                           string.Equals(cuenta.Cuenta.Estado, "Pagada", StringComparison.OrdinalIgnoreCase);
        string estadoPago = pagadaTotal ? "A Plazo (Pagado)" : "A Plazo (Abono)";

        LblDocumentoTitulo.Text = $"COMPROBANTE DE ABONO N° {abono.AbonoID:000000}\n(USO INTERNO - NO VÁLIDO COMO BOLETA)";
        LblDocumentoFecha.Text = abono.Fecha.ToString("dd/MM/yyyy HH:mm");

        LblCliente.Text = $"Cliente: {cuenta.ClienteNombre}";
        if (config.MostrarRutEnTicket && !string.IsNullOrWhiteSpace(cuenta.ClienteRut))
        {
            LblClienteRut.Text = $"RUT: {cuenta.ClienteRut}";
            LblClienteRut.IsVisible = true;
        }
        LblVendedor.Text = $"Operador: {abono.UsuarioOperador}";
        LblMedioPago.Text = $"Pago: {estadoPago}";

        AgregarFilaDetalle($"Ref: {cuenta.DocumentoTexto}", string.Empty);
        AgregarFilaDetalle($"Abono ({abono.MedioPago})", MonedaHelper.Formatear(abono.Monto, conSigno: true));
        if (!string.IsNullOrWhiteSpace(abono.Observacion))
            AgregarFilaDetalle($"Obs: {abono.Observacion}", string.Empty);

        LblNetoTit.Text = "Total Documento";
        LblNeto.Text = MonedaHelper.Formatear(cuenta.Cuenta.MontoOriginal, conSigno: true);
        LblIvaTit.Text = "Total Abonado";
        LblIvaVal.Text = MonedaHelper.Formatear(cuenta.Cuenta.MontoPagado, conSigno: true);
        LblTotalTit.Text = "SALDO PENDIENTE";
        LblTotal.Text = MonedaHelper.Formatear(cuenta.Cuenta.SaldoPendiente, conSigno: true);

        LblPie.Text = string.IsNullOrWhiteSpace(config.MensajePieTicket)
            ? "¡Gracias por su preferencia!"
            : config.MensajePieTicket;
    }

    private void AgregarFilaDetalle(string izquierda, string derecha)
    {
        var row = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) },
            ColumnSpacing = 8
        };
        row.Add(new Label
        {
            Text = izquierda,
            FontFamily = "Consolas",
            FontSize = 11.5,
            TextColor = Color.FromArgb("#0F172A")
        }, 0, 0);
        row.Add(new Label
        {
            Text = derecha,
            FontFamily = "Consolas",
            FontSize = 11.5,
            HorizontalTextAlignment = TextAlignment.End,
            TextColor = Color.FromArgb("#0F172A")
        }, 1, 0);

        StackItems.Children.Add(row);
    }

    private async void OnCerrarClicked(object? sender, EventArgs e)
    {
        await Navigation.PopModalAsync();
    }

    private async void OnImprimirClicked(object? sender, EventArgs e)
    {
        try
        {
            if (_cuentaAbono is not null && _abono is not null)
            {
                string htmlAbono = TicketImpresionHelper.GenerarHtmlComprobanteAbono(_config, _cuentaAbono, _abono);
                await TicketImpresionHelper.ImprimirHtmlAsync(htmlAbono, $"Abono_{_abono.AbonoID}");
                return;
            }

            if (_venta is null)
                return;

            string html = TicketImpresionHelper.GenerarHtmlBoleta(_config, _venta, _detalles);
            await TicketImpresionHelper.ImprimirHtmlAsync(html, $"Doc_{_venta.TipoDocumento}_{(_venta.NroDTE > 0 ? _venta.NroDTE : _venta.NroTicket)}");
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Impresión", $"No se pudo abrir la impresión: {ex.Message}", "Aceptar");
        }
    }
}
