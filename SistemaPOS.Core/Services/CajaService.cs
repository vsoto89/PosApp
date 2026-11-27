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
        string usuarioNormalizado = usuario.Trim();

        return await _db.CajaTurnos
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Usuario == usuarioNormalizado && t.Estado == "Abierta");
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
        if (turno == null || turno.Estado != "Abierta")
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

    public async Task<bool> CerrarTurnoAsync(int turnoId, int efectivoReal, string? observaciones = null)
    {
        var turno = await _db.CajaTurnos.FindAsync(turnoId);
        if (turno == null || turno.Estado != "Abierta")
            return false;

        // Mientras no exista la tabla de ventas migrada, se considera 0 en ventas de efectivo del turno
        int ventasEfectivo = turno.MontoEfectivoVentas;
        int esperado = turno.MontoInicial + ventasEfectivo;

        turno.FechaCierre = DateTime.Now;
        turno.MontoEfectivoReal = efectivoReal;
        turno.Diferencia = efectivoReal - esperado;
        turno.Observaciones = observaciones ?? string.Empty;
        turno.Estado = "Cerrada";

        await _db.SaveChangesAsync();
        return true;
    }
}