using Microsoft.EntityFrameworkCore;
using SistemaPOS.Core.Data;
using SistemaPOS.Core.Helpers;
using SistemaPOS.Core.Models;

namespace SistemaPOS.Core.Services;

public sealed record CuentaPorCobrarResumen(
    CuentaPorCobrar Cuenta,
    string ClienteNombre,
    string ClienteRut,
    string ClienteTelefono,
    int LimiteCredito,
    int DeudaTotalCliente,
    string DocumentoTexto,
    List<AbonoCuentaPorCobrar> Abonos);

public sealed record KpisCuentasPorCobrar(
    int TotalPorCobrar,
    int ClientesConDeuda,
    int CuentasAbiertas,
    int CobradoHoy);

public sealed class CuentaPorCobrarService
{
    private readonly AppDbContext _db;

    public CuentaPorCobrarService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<KpisCuentasPorCobrar> ObtenerKpisAsync()
    {
        var abiertas = await _db.CuentasPorCobrar
            .AsNoTracking()
            .Where(c => c.Estado == "Pendiente" || c.Estado == "Parcial")
            .ToListAsync();

        DateTime hoyInicio = DateTime.Today;
        DateTime hoyFin = hoyInicio.AddDays(1);
        int cobradoHoy = await _db.AbonosCuentasPorCobrar
            .AsNoTracking()
            .Where(a => a.Fecha >= hoyInicio && a.Fecha < hoyFin)
            .SumAsync(a => (int?)a.Monto) ?? 0;

        return new KpisCuentasPorCobrar(
            TotalPorCobrar: abiertas.Sum(c => c.SaldoPendiente),
            ClientesConDeuda: abiertas.Select(c => c.ClienteID).Distinct().Count(),
            CuentasAbiertas: abiertas.Count,
            CobradoHoy: cobradoHoy);
    }

    public async Task<List<CuentaPorCobrarResumen>> ObtenerCuentasAsync(
        string? filtroEstado = null,
        string? busqueda = null,
        int? limite = null)
    {
        var query = _db.CuentasPorCobrar
            .AsNoTracking()
            .Include(c => c.Abonos)
            .AsQueryable();

        if (string.Equals(filtroEstado, "Abiertas", StringComparison.OrdinalIgnoreCase))
            query = query.Where(c => c.Estado == "Pendiente" || c.Estado == "Parcial");
        else if (!string.IsNullOrWhiteSpace(filtroEstado) &&
                 !string.Equals(filtroEstado, "Todas", StringComparison.OrdinalIgnoreCase))
            query = query.Where(c => c.Estado == filtroEstado);

        var ordenada = query
            .OrderByDescending(c => c.Estado == "Pendiente" || c.Estado == "Parcial")
            .ThenByDescending(c => c.FechaEmision);

        var cuentas = string.IsNullOrWhiteSpace(busqueda) && limite is > 0
            ? await ordenada.Take(limite.Value).ToListAsync()
            : await ordenada.ToListAsync();

        if (cuentas.Count == 0)
            return [];

        var clienteIds = cuentas.Select(c => c.ClienteID).Distinct().ToList();
        var ventaIds = cuentas.Select(c => c.VentaID).Distinct().ToList();

        var clientes = await _db.Clientes
            .AsNoTracking()
            .Where(cl => clienteIds.Contains(cl.ClienteID))
            .ToDictionaryAsync(cl => cl.ClienteID);

        var ventas = await _db.Ventas
            .AsNoTracking()
            .Where(v => ventaIds.Contains(v.VentaID))
            .ToDictionaryAsync(v => v.VentaID);

        var deudasPorCliente = await _db.CuentasPorCobrar
            .AsNoTracking()
            .Where(c => clienteIds.Contains(c.ClienteID) && (c.Estado == "Pendiente" || c.Estado == "Parcial"))
            .GroupBy(c => c.ClienteID)
            .Select(g => new { ClienteID = g.Key, Total = g.Sum(x => x.SaldoPendiente) })
            .ToDictionaryAsync(x => x.ClienteID, x => x.Total);

        var resultado = new List<CuentaPorCobrarResumen>(cuentas.Count);
        foreach (var c in cuentas)
        {
            clientes.TryGetValue(c.ClienteID, out var cl);
            ventas.TryGetValue(c.VentaID, out var v);

            string docTexto = v is not null
                ? (v.NroDTE > 0 ? $"{v.Documento} N° {v.NroDTE}" : $"Ticket #{v.NroTicket:000000}")
                : $"Venta #{c.VentaID}";

            resultado.Add(new CuentaPorCobrarResumen(
                Cuenta: c,
                ClienteNombre: cl?.Nombre ?? v?.ClienteNombre ?? "Cliente",
                ClienteRut: cl?.Rut ?? v?.ClienteRut ?? string.Empty,
                ClienteTelefono: cl?.Telefono ?? string.Empty,
                LimiteCredito: cl?.LimiteCredito ?? 0,
                DeudaTotalCliente: deudasPorCliente.GetValueOrDefault(c.ClienteID, 0),
                DocumentoTexto: docTexto,
                Abonos: c.Abonos.OrderByDescending(a => a.Fecha).ToList()));
        }

        if (!string.IsNullOrWhiteSpace(busqueda))
        {
            string f = busqueda.Trim();
            string fRut = RutHelper.Limpiar(f);

            resultado = resultado.Where(r =>
                BuscadorHelper.CoincidePorInicioDePalabra(f, r.ClienteNombre, r.DocumentoTexto) ||
                (!string.IsNullOrWhiteSpace(fRut) &&
                 RutHelper.Limpiar(r.ClienteRut).Contains(fRut, StringComparison.OrdinalIgnoreCase))
            ).ToList();

            if (limite is > 0 && resultado.Count > limite.Value)
                resultado = resultado.Take(limite.Value).ToList();
        }

        return resultado;
    }

    public async Task<AbonoCuentaPorCobrar> RegistrarAbonoAsync(
        int cuentaPorCobrarId,
        int monto,
        string medioPago,
        int cajaTurnoId,
        string usuarioOperador,
        string? observacion = null)
    {
        if (monto <= 0)
            throw new InvalidOperationException("El monto del abono debe ser mayor a $ 0.");

        await using var tr = await _db.Database.BeginTransactionAsync();
        try
        {
            var cuenta = await _db.CuentasPorCobrar
                .FirstOrDefaultAsync(c => c.CuentaPorCobrarID == cuentaPorCobrarId);
            if (cuenta is null)
                throw new InvalidOperationException("La cuenta por cobrar ya no existe.");

            if (cuenta.Estado is "Pagada" or "Anulada" || cuenta.SaldoPendiente <= 0)
                throw new InvalidOperationException($"Esta cuenta ya se encuentra {cuenta.Estado.ToLowerInvariant()}.");

            if (monto > cuenta.SaldoPendiente)
                throw new InvalidOperationException($"El abono ({MonedaHelper.Formatear(monto, conSigno: true)}) supera el saldo pendiente ({MonedaHelper.Formatear(cuenta.SaldoPendiente, conSigno: true)}).");

            var turno = await _db.CajaTurnos
                .FirstOrDefaultAsync(t => t.CajaTurnoID == cajaTurnoId && t.Estado == "Abierta");
            if (turno is null)
                throw new InvalidOperationException("Debes tener un turno de caja abierto para registrar un abono.");

            string medioLimpio = NormalizarMedioAbono(medioPago);
            if (medioLimpio == "Efectivo")
                turno.MontoEfectivoVentas += monto;
            else if (medioLimpio is "Débito" or "Crédito")
                turno.MontoTarjetaVentas += monto;
            else if (medioLimpio == "Transferencia")
                turno.MontoTransferenciaVentas += monto;
            else
                turno.MontoEfectivoVentas += monto;

            var abono = new AbonoCuentaPorCobrar
            {
                CuentaPorCobrarID = cuenta.CuentaPorCobrarID,
                CajaTurnoID = cajaTurnoId,
                Fecha = DateTime.Now,
                Monto = monto,
                MedioPago = medioLimpio,
                UsuarioOperador = string.IsNullOrWhiteSpace(usuarioOperador) ? "Cajero" : usuarioOperador.Trim(),
                Observacion = (observacion ?? string.Empty).Trim()
            };

            _db.AbonosCuentasPorCobrar.Add(abono);

            cuenta.MontoPagado += monto;
            cuenta.SaldoPendiente = Math.Max(0, cuenta.MontoOriginal - cuenta.MontoPagado);
            cuenta.Estado = cuenta.SaldoPendiente == 0 ? "Pagada" : "Parcial";

            await _db.SaveChangesAsync();
            await tr.CommitAsync();
            return abono;
        }
        catch
        {
            await tr.RollbackAsync();
            throw;
        }
    }

    public async Task<AbonoCuentaPorCobrar> RegistrarAbonoMultipleAsync(
        int cuentaPorCobrarId,
        int montoAbono,
        DesglosePagoMultiple desglose,
        int cajaTurnoId,
        string usuarioOperador,
        string? observacion = null)
    {
        if (montoAbono <= 0)
            throw new InvalidOperationException("El monto del abono debe ser mayor a $ 0.");

        await using var tr = await _db.Database.BeginTransactionAsync();
        try
        {
            var cuenta = await _db.CuentasPorCobrar
                .FirstOrDefaultAsync(c => c.CuentaPorCobrarID == cuentaPorCobrarId);
            if (cuenta is null)
                throw new InvalidOperationException("La cuenta por cobrar ya no existe.");

            if (cuenta.Estado is "Pagada" or "Anulada" || cuenta.SaldoPendiente <= 0)
                throw new InvalidOperationException($"Esta cuenta ya se encuentra {cuenta.Estado.ToLowerInvariant()}.");

            if (montoAbono > cuenta.SaldoPendiente)
                throw new InvalidOperationException($"El abono ({MonedaHelper.Formatear(montoAbono, conSigno: true)}) supera el saldo pendiente ({MonedaHelper.Formatear(cuenta.SaldoPendiente, conSigno: true)}).");

            int sumaDesglose = desglose.Efectivo + desglose.Tarjeta + desglose.Transferencia;
            if (sumaDesglose < montoAbono)
                throw new InvalidOperationException("La suma del pago múltiple es menor al monto del abono.");

            var turno = await _db.CajaTurnos
                .FirstOrDefaultAsync(t => t.CajaTurnoID == cajaTurnoId && t.Estado == "Abierta");
            if (turno is null)
                throw new InvalidOperationException("Debes tener un turno de caja abierto para registrar un abono.");

            int vuelto = Math.Max(0, sumaDesglose - montoAbono);
            int efectivoNeto = Math.Max(0, desglose.Efectivo - vuelto);

            turno.MontoEfectivoVentas += efectivoNeto;
            turno.MontoTarjetaVentas += desglose.Tarjeta;
            turno.MontoTransferenciaVentas += desglose.Transferencia;

            var abono = new AbonoCuentaPorCobrar
            {
                CuentaPorCobrarID = cuenta.CuentaPorCobrarID,
                CajaTurnoID = cajaTurnoId,
                Fecha = DateTime.Now,
                Monto = montoAbono,
                MedioPago = "Múltiple",
                UsuarioOperador = string.IsNullOrWhiteSpace(usuarioOperador) ? "Cajero" : usuarioOperador.Trim(),
                Observacion = (observacion ?? string.Empty).Trim()
            };

            _db.AbonosCuentasPorCobrar.Add(abono);

            cuenta.MontoPagado += montoAbono;
            cuenta.SaldoPendiente = Math.Max(0, cuenta.MontoOriginal - cuenta.MontoPagado);
            cuenta.Estado = cuenta.SaldoPendiente == 0 ? "Pagada" : "Parcial";

            await _db.SaveChangesAsync();
            await tr.CommitAsync();
            return abono;
        }
        catch
        {
            await tr.RollbackAsync();
            throw;
        }
    }

    private static string NormalizarMedioAbono(string? raw)
    {
        string limpio = (raw ?? string.Empty).Trim();
        if (limpio.Contains("DÉBITO", StringComparison.OrdinalIgnoreCase) || limpio.Contains("DEBITO", StringComparison.OrdinalIgnoreCase))
            return "Débito";
        if (limpio.Contains("CRÉDITO", StringComparison.OrdinalIgnoreCase) || limpio.Contains("CREDITO", StringComparison.OrdinalIgnoreCase))
            return "Crédito";
        if (limpio.Contains("TRANSFER", StringComparison.OrdinalIgnoreCase))
            return "Transferencia";
        return "Efectivo";
    }
}
