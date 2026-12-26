using Microsoft.EntityFrameworkCore;
using SistemaPOS.Core.Data;
using SistemaPOS.Core.Helpers;
using SistemaPOS.Core.Models;

namespace SistemaPOS.Core.Services;

public class FolioService
{
    private readonly AppDbContext _db;

    public FolioService(AppDbContext db)
    {
        _db = db;
    }

    public static string ObtenerNombreDocumento(int tipoDocumento) => tipoDocumento switch
    {
        39 => "Boleta Electrónica",
        33 => "Factura Electrónica",
        61 => "Nota de Crédito Electrónica",
        56 => "Nota de Débito Electrónica",
        52 => "Guía de Despacho Electrónica",
        _ => $"Documento ({tipoDocumento})"
    };

    public async Task<List<Folio>> ObtenerFoliosAsync(
        int? tipoDocumento = null,
        string? busqueda = null)
    {
        var query = _db.Folios.AsNoTracking().AsQueryable();

        if (tipoDocumento.HasValue)
            query = query.Where(f => f.TipoDocumento == tipoDocumento.Value);

        var lista = await query
            .OrderBy(f => f.TipoDocumento)
            .ThenByDescending(f => f.Activo)
            .ThenBy(f => f.Desde)
            .ToListAsync();

        if (!string.IsNullOrWhiteSpace(busqueda))
        {
            lista = lista
                .Where(f => BuscadorHelper.CoincidePorInicioDePalabra(
                    busqueda,
                    f.TipoDocumento.ToString(),
                    f.Documento,
                    f.Desde.ToString(),
                    f.Hasta.ToString(),
                    f.Observacion ?? string.Empty))
                .ToList();
        }

        return lista;
    }

    public async Task<Folio> GuardarRangoAsync(Folio modelo)
    {
        if (modelo.Desde <= 0)
            throw new InvalidOperationException("El folio 'Desde' debe ser mayor a 0.");

        if (modelo.Hasta < modelo.Desde)
            throw new InvalidOperationException("El folio 'Hasta' debe ser mayor o igual que 'Desde'.");

        if (modelo.UltimoUsado != 0 && (modelo.UltimoUsado < modelo.Desde - 1 || modelo.UltimoUsado > modelo.Hasta))
            throw new InvalidOperationException($"El último folio usado debe ser 0 o estar entre {modelo.Desde} y {modelo.Hasta}.");

        bool traslape = await _db.Folios.AnyAsync(f =>
            f.FolioID != modelo.FolioID &&
            f.TipoDocumento == modelo.TipoDocumento &&
            f.Desde <= modelo.Hasta &&
            f.Hasta >= modelo.Desde);

        if (traslape)
            throw new InvalidOperationException($"Ya existe un rango registrado que se cruza con {modelo.Desde}–{modelo.Hasta} para {ObtenerNombreDocumento(modelo.TipoDocumento)}.");

        modelo.Documento = ObtenerNombreDocumento(modelo.TipoDocumento);
        modelo.Observacion = string.IsNullOrWhiteSpace(modelo.Observacion) ? null : modelo.Observacion.Trim();

        if (modelo.UltimoUsado >= modelo.Hasta)
            modelo.Activo = false;

        if (modelo.FolioID == 0)
        {
            _db.Folios.Add(modelo);
            await _db.SaveChangesAsync();
            return modelo;
        }

        var existente = await _db.Folios.FirstOrDefaultAsync(f => f.FolioID == modelo.FolioID)
            ?? throw new InvalidOperationException("No se encontró el rango de folios a actualizar.");

        existente.TipoDocumento = modelo.TipoDocumento;
        existente.Documento = modelo.Documento;
        existente.Desde = modelo.Desde;
        existente.Hasta = modelo.Hasta;
        existente.UltimoUsado = modelo.UltimoUsado;
        existente.FechaAutorizacion = modelo.FechaAutorizacion;
        existente.Activo = modelo.UltimoUsado < modelo.Hasta && modelo.Activo;
        existente.Observacion = modelo.Observacion;

        await _db.SaveChangesAsync();
        return existente;
    }

    public async Task EliminarRangoAsync(int folioId)
    {
        var existente = await _db.Folios.FirstOrDefaultAsync(f => f.FolioID == folioId);
        if (existente is null)
            return;

        if (existente.Consumidos > 0)
            throw new InvalidOperationException("No se puede eliminar un rango que ya tiene folios consumidos. Puedes desactivarlo.");

        _db.Folios.Remove(existente);
        await _db.SaveChangesAsync();
    }

    public async Task<int> ConsumirSiguienteFolioAsync(int tipoDocumento)
    {
        var rango = await _db.Folios
            .Where(f => f.TipoDocumento == tipoDocumento && f.Activo && f.UltimoUsado < f.Hasta)
            .OrderBy(f => f.Desde)
            .FirstOrDefaultAsync();

        if (rango is null)
            throw new InvalidOperationException($"No hay folios disponibles para {ObtenerNombreDocumento(tipoDocumento)}.");

        int siguiente = rango.UltimoUsado < rango.Desde ? rango.Desde : rango.UltimoUsado + 1;
        rango.UltimoUsado = siguiente;
        if (rango.UltimoUsado >= rango.Hasta)
            rango.Activo = false;

        await _db.SaveChangesAsync();
        return siguiente;
    }
}
