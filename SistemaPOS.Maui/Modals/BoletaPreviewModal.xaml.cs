using SistemaPOS.Core.Helpers;
using SistemaPOS.Core.Models;
using SistemaPOS.Maui.Helpers;

namespace SistemaPOS.Maui.Modals;

public partial class BoletaPreviewModal : ContentPage
{
    private readonly ConfiguracionPos _config;
    private readonly Venta _venta;
    private readonly IReadOnlyList<VentaDetalle> _detalles;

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

        LblDocumentoTitulo.Text = esTicketAtencion
            ? $"TICKET DE ATENCIÓN #{venta.NroTicket:000000}\n(NO VÁLIDO COMO BOLETA)"
            : (venta.NroDTE > 0
                ? $"{venta.Documento.ToUpperInvariant()} N° {venta.NroDTE}"
                : $"{venta.Documento.ToUpperInvariant()} #{venta.NroTicket:000000}");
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

        if (venta.Descuento > 0)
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

        LblPie.Text = esTicketAtencion
            ? "Presente este ticket en CAJA para pagar"
            : (string.IsNullOrWhiteSpace(config.MensajePieTicket)
                ? "¡Gracias por su compra!"
                : config.MensajePieTicket);
    }

    private async void OnCerrarClicked(object? sender, EventArgs e)
    {
        await Navigation.PopModalAsync();
    }

    private async void OnImprimirClicked(object? sender, EventArgs e)
    {
        try
        {
            string html = TicketImpresionHelper.GenerarHtmlBoleta(_config, _venta, _detalles);
            await TicketImpresionHelper.ImprimirHtmlAsync(html, $"Doc_{_venta.TipoDocumento}_{(_venta.NroDTE > 0 ? _venta.NroDTE : _venta.NroTicket)}");
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Impresión", $"No se pudo abrir la impresión: {ex.Message}", "Aceptar");
        }
    }
}
