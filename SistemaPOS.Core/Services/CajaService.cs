using Microsoft.EntityFrameworkCore;
using SistemaPOS.Core.Data;
using SistemaPOS.Core.Models;

namespace SistemaPOS.Core.Services;

public class CajaService
{
    private readonly AppDbContext _db;
    public const int HorasTurnoPorDefecto = 9;

    public CajaService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<CajaTurno?> ObtenerTurnoAbiertoAsync(string usuario)
    {
        string usuarioNormalizado = usuario.Trim().ToLowerInvariant();

        return await _db.CajaTurnos
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Usuario.ToLower() == usuarioNormalizado && t.Estado == "Abierta");
    }

    public async Task<List<CajaTurno>> ObtenerTurnosExpiradosDeOtrosAsync(string usuarioActual)
    {
        string usuarioNormalizado = usuarioActual.Trim();
        DateTime ahora = DateTime.Now;

        return await _db.CajaTurnos
            .AsNoTracking()
            .Where(t => t.Estado == "Abierta"
                     && t.Usuario != usuarioNormalizado
                     && t.FechaLimite.HasValue
                     && t.FechaLimite.Value < ahora)
            .ToListAsync();
    }

    public async Task<CajaTurno> AbrirTurnoAsync(string usuario, int montoInicial, int? horasTurno = null)
    {
        if (string.IsNullOrWhiteSpace(usuario))
            throw new ArgumentException("El usuario del turno es obligatorio.", nameof(usuario));

        if (montoInicial < 0)
            throw new ArgumentOutOfRangeException(nameof(montoInicial), "El monto inicial no puede ser negativo.");

        string usuarioNormalizado = usuario.Trim();

        var turnoExistente = await _db.CajaTurnos
            .FirstOrDefaultAsync(t => t.Usuario == usuarioNormalizado && t.Estado == "Abierta");

        if (turnoExistente != null)
            return turnoExistente;

        int horasAsignadas = (horasTurno.HasValue && horasTurno.Value > 0)
            ? horasTurno.Value
            : HorasTurnoPorDefecto;

        DateTime ahora = DateTime.Now;

        var nuevoTurno = new CajaTurno
        {
            Usuario = usuarioNormalizado,
            FechaApertura = ahora,
            FechaLimite = ahora.AddHours(horasAsignadas),
            HorasExtendidas = 0,
            MontoInicial = montoInicial,
            Estado = "Abierta"
        };

        _db.CajaTurnos.Add(nuevoTurno);
        await _db.SaveChangesAsync();

        return nuevoTurno;
    }

    public async Task<bool> ExtenderTurnoAsync(int turnoId, int horasExtras, string usuarioAdmin)
    {
        if (horasExtras <= 0)
            return false;

        var turno = await _db.CajaTurnos.FindAsync(turnoId);
        if (turno == null || !turno.Estado.Equals("Abierta", StringComparison.OrdinalIgnoreCase))
            return false;

        DateTime baseCalculo = turno.FechaLimite.HasValue && turno.FechaLimite.Value > DateTime.Now
            ? turno.FechaLimite.Value
            : DateTime.Now;

        turno.FechaLimite = baseCalculo.AddHours(horasExtras);
        turno.HorasExtendidas += horasExtras;

        string adminLimpio = string.IsNullOrWhiteSpace(usuarioAdmin) ? "admin" : usuarioAdmin.Trim();
        string auditoria = $"[Extensión +{horasExtras}h autorizada por Admin '{adminLimpio}' el {DateTime.Now:dd/MM/yyyy HH:mm}]";

        turno.Observaciones = string.IsNullOrWhiteSpace(turno.Observaciones)
            ? auditoria
            : $"{turno.Observaciones} {auditoria}";

        await _db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> CerrarTurnoAsync(
        int turnoId,
        int efectivoReal,
        string? observaciones = null,
        int? montoEfectivoVentas = null,
        int? montoTarjetaVentas = null,
        int? montoTransferenciaVentas = null,
        int? montoCreditoComercial = null,
        string? usuarioAdminAutorizador = null,
        bool cierrePorExpiracion = false)
    {
        var turno = await _db.CajaTurnos.FindAsync(turnoId);
        if (turno == null || !turno.Estado.Equals("Abierta", StringComparison.OrdinalIgnoreCase))
            return false;

        // Calcular esperado ANTES de sobrescribir con valores declarados del cierre
        int ventasEfectivoBase = montoEfectivoVentas ?? turno.MontoEfectivoVentas;
        int esperado = turno.MontoInicial + ventasEfectivoBase;

        if (montoEfectivoVentas.HasValue)
            turno.MontoEfectivoVentas = montoEfectivoVentas.Value;

        if (montoTarjetaVentas.HasValue)
            turno.MontoTarjetaVentas = montoTarjetaVentas.Value;

        if (montoTransferenciaVentas.HasValue)
            turno.MontoTransferenciaVentas = montoTransferenciaVentas.Value;

        if (montoCreditoComercial.HasValue)
            turno.MontoCreditoComercial = montoCreditoComercial.Value;

        turno.FechaCierre = DateTime.Now;
        turno.MontoEfectivoReal = efectivoReal;
        turno.Diferencia = efectivoReal - esperado;
        turno.Estado = "Cerrada";

        List<string> notas = new();

        if (!string.IsNullOrWhiteSpace(usuarioAdminAutorizador) || cierrePorExpiracion)
        {
            string adminTexto = string.IsNullOrWhiteSpace(usuarioAdminAutorizador)
                ? "no especificado"
                : usuarioAdminAutorizador.Trim();

            string prefijo = cierrePorExpiracion
                ? $"[Cierre en turno expirado gestionado/autorizado por Admin '{adminTexto}' el {DateTime.Now:dd/MM/yyyy HH:mm}]"
                : $"[Cierre autorizado por Admin '{adminTexto}' el {DateTime.Now:dd/MM/yyyy HH:mm}]";

            notas.Add(prefijo);
        }

        if (!string.IsNullOrWhiteSpace(observaciones))
        {
            notas.Add(observaciones.Trim());
        }

        string textoCierre = string.Join(" ", notas);
        if (!string.IsNullOrWhiteSpace(textoCierre))
        {
            turno.Observaciones = string.IsNullOrWhiteSpace(turno.Observaciones)
                ? textoCierre
                : $"{turno.Observaciones} | {textoCierre}";
        }

        await _db.SaveChangesAsync();
        return true;
    }

    public sealed record SugerenciaEfectivoCierre(int MontoEfectivoReal, int CajaTurnoId, DateTime? FechaCierre, string Usuario);

    public async Task<SugerenciaEfectivoCierre?> ObtenerUltimoCierreEfectivoAsync()
    {
        var ultimoCerrado = await _db.CajaTurnos
            .AsNoTracking()
            .Where(t => t.Estado == "Cerrada" && t.MontoEfectivoReal.HasValue)
            .OrderByDescending(t => t.FechaCierre ?? t.FechaApertura)
            .ThenByDescending(t => t.CajaTurnoID)
            .FirstOrDefaultAsync();

        if (ultimoCerrado?.MontoEfectivoReal is null)
        {
            return null;
        }

        return new SugerenciaEfectivoCierre(
            MontoEfectivoReal: ultimoCerrado.MontoEfectivoReal.Value,
            CajaTurnoId: ultimoCerrado.CajaTurnoID,
            FechaCierre: ultimoCerrado.FechaCierre,
            Usuario: ultimoCerrado.Usuario);
    }
}