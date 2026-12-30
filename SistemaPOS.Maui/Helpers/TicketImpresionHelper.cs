using System.Net;
using System.Text;
using SistemaPOS.Core.Helpers;
using SistemaPOS.Core.Models;
using SistemaPOS.Core.Services;

namespace SistemaPOS.Maui.Helpers;

public static class TicketImpresionHelper
{
    public static string GenerarHtmlBoleta(
        ConfiguracionPos config,
        Venta venta,
        IReadOnlyList<VentaDetalle> detalles)
    {
        int anchoMm = config.AnchoTicketMm == 58 ? 58 : 80;
        string tituloEmpresa = string.IsNullOrWhiteSpace(config.NombreFantasia)
            ? (string.IsNullOrWhiteSpace(config.RazonSocial) ? "POS SYSTEM" : config.RazonSocial)
            : config.NombreFantasia;

        bool esAbonoReserva = venta.DocReferenciaTipo == 900;
        bool esTicketAtencion = venta.TipoDocumento == 0;
        string numeroDoc = esAbonoReserva
            ? $"COMPROBANTE ABONO PEDIDO #{venta.DocReferenciaFolio:0000}"
            : (esTicketAtencion
                ? $"TICKET DE ATENCIÓN #{venta.NroTicket:000000}"
                : (venta.NroDTE > 0
                    ? $"{venta.Documento} N° {venta.NroDTE}"
                    : $"{venta.Documento} #{venta.NroTicket:000000}"));

        var sb = new StringBuilder();
        sb.AppendLine("<!DOCTYPE html><html lang='es'><head><meta charset='utf-8'/>");
        sb.AppendLine($"<title>{WebUtility.HtmlEncode(numeroDoc)}</title>");
        sb.AppendLine("<style>");
        sb.AppendLine($"@page {{ size: {anchoMm}mm auto; margin: 2mm; }}");
        sb.AppendLine($"body {{ font-family: 'Consolas', 'Courier New', monospace; font-size: {(anchoMm == 58 ? 11 : 12)}px; width: {anchoMm - 4}mm; margin: 0 auto; color: #000; background: #fff; }}");
        sb.AppendLine(".center { text-align: center; }");
        sb.AppendLine(".bold { font-weight: bold; }");
        sb.AppendLine(".line { border-top: 1px dashed #000; margin: 6px 0; }");
        sb.AppendLine("table { width: 100%; border-collapse: collapse; }");
        sb.AppendLine("td { padding: 2px 0; vertical-align: top; }");
        sb.AppendLine(".right { text-align: right; white-space: nowrap; }");
        sb.AppendLine("@media print { .no-print { display: none; } }");
        sb.AppendLine("</style></head><body>");

        sb.AppendLine($"<div class='center bold' style='font-size:14px'>{WebUtility.HtmlEncode(tituloEmpresa)}</div>");
        if (!esTicketAtencion)
        {
            if (!string.IsNullOrWhiteSpace(config.RazonSocial) && config.RazonSocial != tituloEmpresa)
                sb.AppendLine($"<div class='center'>{WebUtility.HtmlEncode(config.RazonSocial)}</div>");
            if (!string.IsNullOrWhiteSpace(config.RutEmpresa))
                sb.AppendLine($"<div class='center'>RUT: {WebUtility.HtmlEncode(config.RutEmpresa)}</div>");
            if (!string.IsNullOrWhiteSpace(config.Giro))
                sb.AppendLine($"<div class='center'>{WebUtility.HtmlEncode(config.Giro)}</div>");
            if (!string.IsNullOrWhiteSpace(config.Direccion))
                sb.AppendLine($"<div class='center'>{WebUtility.HtmlEncode(config.Direccion)}{(string.IsNullOrWhiteSpace(config.ComunaCiudad) ? "" : $", {WebUtility.HtmlEncode(config.ComunaCiudad)}")}</div>");
            if (!string.IsNullOrWhiteSpace(config.Telefono))
                sb.AppendLine($"<div class='center'>Tel: {WebUtility.HtmlEncode(config.Telefono)}</div>");
        }

        sb.AppendLine("<div class='line'></div>");
        sb.AppendLine($"<div class='center bold'>{WebUtility.HtmlEncode(numeroDoc)}</div>");
        if (esAbonoReserva)
            sb.AppendLine("<div class='center bold' style='font-size:11px'>(USO INTERNO - ABONO DE RESERVA)</div>");
        else if (esTicketAtencion)
            sb.AppendLine("<div class='center bold' style='font-size:11px'>(NO VÁLIDO COMO BOLETA)</div>");
        sb.AppendLine($"<div class='center'>{venta.FecDoc:dd/MM/yyyy HH:mm}</div>");
        sb.AppendLine("<div class='line'></div>");

        sb.AppendLine($"<div><b>Cliente:</b> {WebUtility.HtmlEncode(venta.ClienteNombre)}</div>");
        if (config.MostrarRutEnTicket && !string.IsNullOrWhiteSpace(venta.ClienteRut))
            sb.AppendLine($"<div><b>RUT:</b> {WebUtility.HtmlEncode(venta.ClienteRut)}</div>");
        sb.AppendLine($"<div><b>Vendedor:</b> {WebUtility.HtmlEncode(venta.Vendedor)}</div>");
        if (!string.IsNullOrWhiteSpace(venta.MedioPago))
            sb.AppendLine($"<div><b>Pago:</b> {WebUtility.HtmlEncode(venta.MedioPago)}</div>");

        sb.AppendLine("<div class='line'></div>");
        sb.AppendLine("<table>");
        foreach (var d in detalles)
        {
            string cant = string.Equals(d.Unidad, "gr", StringComparison.OrdinalIgnoreCase)
                ? (d.Cantidad >= 1000 ? $"{d.Cantidad / 1000m:0.###}Kg" : $"{d.Cantidad}g")
                : $"{d.Cantidad}x";
            sb.AppendLine($"<tr><td>{WebUtility.HtmlEncode(cant)} {WebUtility.HtmlEncode(d.NombreProducto)}</td><td class='right'>{WebUtility.HtmlEncode(MonedaHelper.Formatear(d.SubTotal, conSigno: true))}</td></tr>");
        }
        sb.AppendLine("</table>");
        sb.AppendLine("<div class='line'></div>");

        sb.AppendLine("<table>");
        if (esAbonoReserva)
        {
            int totalPedido = venta.SubTotal > 0 ? venta.SubTotal : venta.Total;
            bool pendiente = string.Equals(venta.Estado, "Pendiente", StringComparison.OrdinalIgnoreCase);
            int abonadoAcum = pendiente ? venta.Descuento + venta.Total : venta.Descuento;
            int saldoRestante = Math.Max(0, totalPedido - abonadoAcum);
            sb.AppendLine($"<tr><td>Total Pedido #{venta.DocReferenciaFolio:0000}</td><td class='right'>{MonedaHelper.Formatear(totalPedido, conSigno: true)}</td></tr>");
            sb.AppendLine($"<tr><td>Abonado Acumulado</td><td class='right'>{MonedaHelper.Formatear(abonadoAcum, conSigno: true)}</td></tr>");
            sb.AppendLine($"<tr><td>Saldo Pendiente</td><td class='right'>{MonedaHelper.Formatear(saldoRestante, conSigno: true)}</td></tr>");
            sb.AppendLine($"<tr class='bold' style='font-size:14px'><td>ABONO {(pendiente ? "A PAGAR" : "PAGADO")}</td><td class='right'>{MonedaHelper.Formatear(venta.Total, conSigno: true)}</td></tr>");
        }
        else
        {
            if (venta.Descuento > 0)
                sb.AppendLine($"<tr><td>Descuento</td><td class='right'>-{MonedaHelper.Formatear(venta.Descuento, conSigno: true)}</td></tr>");
            sb.AppendLine($"<tr><td>Neto</td><td class='right'>{MonedaHelper.Formatear(venta.Neto, conSigno: true)}</td></tr>");
            sb.AppendLine($"<tr><td>IVA ({config.PorcentajeIva}%)</td><td class='right'>{MonedaHelper.Formatear(venta.Iva, conSigno: true)}</td></tr>");
            sb.AppendLine($"<tr class='bold' style='font-size:14px'><td>TOTAL</td><td class='right'>{MonedaHelper.Formatear(venta.Total, conSigno: true)}</td></tr>");
        }
        if (venta.Vuelto > 0)
        {
            sb.AppendLine($"<tr><td>Paga con</td><td class='right'>{MonedaHelper.Formatear(venta.Total + venta.Vuelto, conSigno: true)}</td></tr>");
            sb.AppendLine($"<tr><td>Vuelto</td><td class='right'>{MonedaHelper.Formatear(venta.Vuelto, conSigno: true)}</td></tr>");
        }
        sb.AppendLine("</table>");

        string pie = esAbonoReserva
            ? "Comprobante interno de abono - Conserve para retirar su pedido"
            : (esTicketAtencion
                ? "Presente este ticket en CAJA para pagar"
                : config.MensajePieTicket);

        if (!string.IsNullOrWhiteSpace(pie))
        {
            sb.AppendLine("<div class='line'></div>");
            sb.AppendLine($"<div class='center'>{WebUtility.HtmlEncode(pie)}</div>");
        }

        sb.AppendLine("<div class='no-print center' style='margin-top:12px'><button onclick='window.print()' style='padding:8px 18px;font-size:13px;cursor:pointer'>Imprimir</button></div>");
        sb.AppendLine("<script>window.onload = function(){ setTimeout(function(){ window.print(); }, 250); };</script>");
        sb.AppendLine("</body></html>");
        return sb.ToString();
    }

    public static string GenerarHtmlComprobanteAbono(
        ConfiguracionPos config,
        CuentaPorCobrarResumen cuenta,
        AbonoCuentaPorCobrar abono)
    {
        int anchoMm = config.AnchoTicketMm == 58 ? 58 : 80;
        string tituloEmpresa = string.IsNullOrWhiteSpace(config.NombreFantasia)
            ? (string.IsNullOrWhiteSpace(config.RazonSocial) ? "POS SYSTEM" : config.RazonSocial)
            : config.NombreFantasia;

        bool pagadaTotal = cuenta.Cuenta.SaldoPendiente <= 0 ||
                           string.Equals(cuenta.Cuenta.Estado, "Pagada", StringComparison.OrdinalIgnoreCase);
        string estadoPago = pagadaTotal ? "A Plazo (Pagado)" : "A Plazo (Abono)";

        var sb = new StringBuilder();
        sb.AppendLine("<!DOCTYPE html><html lang='es'><head><meta charset='utf-8'/>");
        sb.AppendLine($"<title>Comprobante de Abono #{abono.AbonoID:000000}</title>");
        sb.AppendLine("<style>");
        sb.AppendLine($"@page {{ size: {anchoMm}mm auto; margin: 2mm; }}");
        sb.AppendLine($"body {{ font-family: 'Consolas', 'Courier New', monospace; font-size: {(anchoMm == 58 ? 11 : 12)}px; width: {anchoMm - 4}mm; margin: 0 auto; color: #000; background: #fff; }}");
        sb.AppendLine(".center { text-align: center; }");
        sb.AppendLine(".bold { font-weight: bold; }");
        sb.AppendLine(".line { border-top: 1px dashed #000; margin: 6px 0; }");
        sb.AppendLine("table { width: 100%; border-collapse: collapse; }");
        sb.AppendLine("td { padding: 2px 0; vertical-align: top; }");
        sb.AppendLine(".right { text-align: right; white-space: nowrap; }");
        sb.AppendLine("@media print { .no-print { display: none; } }");
        sb.AppendLine("</style></head><body>");

        sb.AppendLine($"<div class='center bold' style='font-size:14px'>{WebUtility.HtmlEncode(tituloEmpresa)}</div>");
        if (!string.IsNullOrWhiteSpace(config.RutEmpresa))
            sb.AppendLine($"<div class='center'>RUT: {WebUtility.HtmlEncode(config.RutEmpresa)}</div>");
        if (!string.IsNullOrWhiteSpace(config.Direccion))
            sb.AppendLine($"<div class='center'>{WebUtility.HtmlEncode(config.Direccion)}{(string.IsNullOrWhiteSpace(config.ComunaCiudad) ? "" : $", {WebUtility.HtmlEncode(config.ComunaCiudad)}")}</div>");

        sb.AppendLine("<div class='line'></div>");
        sb.AppendLine($"<div class='center bold'>COMPROBANTE DE ABONO N° {abono.AbonoID:000000}</div>");
        sb.AppendLine("<div class='center bold' style='font-size:11px'>(USO INTERNO - NO VÁLIDO COMO BOLETA)</div>");
        sb.AppendLine($"<div class='center'>{abono.Fecha:dd/MM/yyyy HH:mm}</div>");
        sb.AppendLine("<div class='line'></div>");

        sb.AppendLine($"<div><b>Ref. Doc.:</b> {WebUtility.HtmlEncode(cuenta.DocumentoTexto)}</div>");
        sb.AppendLine($"<div><b>Cliente:</b> {WebUtility.HtmlEncode(cuenta.ClienteNombre)}</div>");
        if (config.MostrarRutEnTicket && !string.IsNullOrWhiteSpace(cuenta.ClienteRut))
            sb.AppendLine($"<div><b>RUT:</b> {WebUtility.HtmlEncode(cuenta.ClienteRut)}</div>");
        sb.AppendLine($"<div><b>Operador:</b> {WebUtility.HtmlEncode(abono.UsuarioOperador)}</div>");
        sb.AppendLine($"<div><b>Pago:</b> {WebUtility.HtmlEncode(estadoPago)}</div>");
        sb.AppendLine($"<div><b>Medio:</b> {WebUtility.HtmlEncode(abono.MedioPago)}</div>");
        if (!string.IsNullOrWhiteSpace(abono.Observacion))
            sb.AppendLine($"<div><b>Obs.:</b> {WebUtility.HtmlEncode(abono.Observacion)}</div>");

        sb.AppendLine("<div class='line'></div>");
        sb.AppendLine("<table>");
        sb.AppendLine($"<tr><td>Total Documento</td><td class='right'>{WebUtility.HtmlEncode(MonedaHelper.Formatear(cuenta.Cuenta.MontoOriginal, conSigno: true))}</td></tr>");
        sb.AppendLine($"<tr class='bold'><td>Abono Registrado</td><td class='right'>{WebUtility.HtmlEncode(MonedaHelper.Formatear(abono.Monto, conSigno: true))}</td></tr>");
        sb.AppendLine($"<tr><td>Total Abonado</td><td class='right'>{WebUtility.HtmlEncode(MonedaHelper.Formatear(cuenta.Cuenta.MontoPagado, conSigno: true))}</td></tr>");
        sb.AppendLine($"<tr class='bold' style='font-size:14px'><td>SALDO PENDIENTE</td><td class='right'>{WebUtility.HtmlEncode(MonedaHelper.Formatear(cuenta.Cuenta.SaldoPendiente, conSigno: true))}</td></tr>");
        sb.AppendLine("</table>");

        if (!string.IsNullOrWhiteSpace(config.MensajePieTicket))
        {
            sb.AppendLine("<div class='line'></div>");
            sb.AppendLine($"<div class='center'>{WebUtility.HtmlEncode(config.MensajePieTicket)}</div>");
        }

        sb.AppendLine("<div class='no-print center' style='margin-top:12px'><button onclick='window.print()' style='padding:8px 18px;font-size:13px;cursor:pointer'>Imprimir</button></div>");
        sb.AppendLine("<script>window.onload = function(){ setTimeout(function(){ window.print(); }, 250); };</script>");
        sb.AppendLine("</body></html>");
        return sb.ToString();
    }

    public static async Task ImprimirHtmlAsync(string html, string prefijoNombre = "Ticket")
    {
        string ruta = Path.Combine(FileSystem.CacheDirectory, $"{prefijoNombre}_{DateTime.Now:yyyyMMdd_HHmmss}.html");
        await File.WriteAllTextAsync(ruta, html, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        await Launcher.Default.OpenAsync(new OpenFileRequest
        {
            Title = "Imprimir Boleta / Ticket",
            File = new ReadOnlyFile(ruta)
        });
    }
}
