using Microsoft.EntityFrameworkCore;
using SistemaPOS.Core.Data;
using SistemaPOS.Core.Helpers;
using SistemaPOS.Core.Models;

namespace SistemaPOS.Core.Services;

public sealed class ClienteService
{
    private readonly AppDbContext _db;

    public ClienteService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<List<Cliente>> ObtenerClientesAsync(bool? soloActivos = true, string? filtro = null, int? limite = null)
    {
        await AppDbContext.AsegurarEsquemaPreciosAsync(_db);
        var query = _db.Clientes.AsNoTracking().AsQueryable();

        if (soloActivos.HasValue)
            query = query.Where(c => c.Activo == soloActivos.Value);

        var ordenada = query.OrderBy(c => c.Nombre);

        var lista = string.IsNullOrWhiteSpace(filtro) && limite is > 0
            ? await ordenada.Take(limite.Value).ToListAsync()
            : await ordenada.ToListAsync();

        if (!string.IsNullOrWhiteSpace(filtro))
        {
            string f = filtro.Trim();
            string fRut = RutHelper.Limpiar(f);

            lista = lista.Where(c =>
                BuscadorHelper.CoincidePorInicioDePalabra(f, c.Nombre, c.Giro) ||
                (!string.IsNullOrWhiteSpace(fRut) &&
                 RutHelper.Limpiar(c.Rut).Contains(fRut, StringComparison.OrdinalIgnoreCase))
            ).ToList();
            if (limite is > 0 && lista.Count > limite.Value)
                lista = lista.Take(limite.Value).ToList();
        }

        return lista;
    }

    public Task<Cliente?> ObtenerPorIdAsync(int clienteId)
    {
        return _db.Clientes.AsNoTracking().FirstOrDefaultAsync(c => c.ClienteID == clienteId);
    }

    public async Task<Cliente?> ObtenerPorRutAsync(string rut)
    {
        string rutFormateado = RutHelper.FormatearEnVivo(rut);
        if (string.IsNullOrWhiteSpace(rutFormateado))
            return null;

        return await _db.Clientes.AsNoTracking()
            .FirstOrDefaultAsync(c => c.Rut == rutFormateado);
    }

    public async Task<Cliente> GuardarClienteAsync(Cliente modelo)
    {
        string rutFormateado = RutHelper.FormatearEnVivo(modelo.Rut);
        if (string.IsNullOrWhiteSpace(rutFormateado) || !RutHelper.EsValido(rutFormateado))
            throw new InvalidOperationException("El RUT ingresado no es válido.");

        string nombre = (modelo.Nombre ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(nombre))
            throw new InvalidOperationException("El nombre o razón social es obligatorio.");

        var duplicado = await _db.Clientes
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Rut == rutFormateado && c.ClienteID != modelo.ClienteID);

        if (duplicado is not null)
            throw new InvalidOperationException($"Ya existe un cliente registrado con el RUT {rutFormateado} ({duplicado.Nombre}).");

        if (modelo.ClienteID <= 0)
        {
            var nuevo = new Cliente
            {
                Rut = rutFormateado,
                Nombre = nombre,
                Giro = (modelo.Giro ?? string.Empty).Trim(),
                Direccion = (modelo.Direccion ?? string.Empty).Trim(),
                Comuna = (modelo.Comuna ?? string.Empty).Trim(),
                Telefono = (modelo.Telefono ?? string.Empty).Trim(),
                Email = (modelo.Email ?? string.Empty).Trim(),
                TieneCredito = modelo.TieneCredito,
                LimiteCredito = modelo.TieneCredito ? Math.Max(0, modelo.LimiteCredito) : 0,
                DiasPlazo = modelo.TieneCredito ? Math.Clamp(modelo.DiasPlazo <= 0 ? 30 : modelo.DiasPlazo, 1, 365) : 30,
                ListaPrecioAsignada = Math.Clamp(modelo.ListaPrecioAsignada, 1, 10),
                Activo = true,
                FechaRegistro = DateTime.Now
            };

            _db.Clientes.Add(nuevo);
            await _db.SaveChangesAsync();
            return nuevo;
        }

        var existente = await _db.Clientes.FirstOrDefaultAsync(c => c.ClienteID == modelo.ClienteID);
        if (existente is null)
            throw new InvalidOperationException("El cliente seleccionado ya no existe.");

        existente.Rut = rutFormateado;
        existente.Nombre = nombre;
        existente.Giro = (modelo.Giro ?? string.Empty).Trim();
        existente.Direccion = (modelo.Direccion ?? string.Empty).Trim();
        existente.Comuna = (modelo.Comuna ?? string.Empty).Trim();
        existente.Telefono = (modelo.Telefono ?? string.Empty).Trim();
        existente.Email = (modelo.Email ?? string.Empty).Trim();
        existente.TieneCredito = modelo.TieneCredito;
        existente.LimiteCredito = modelo.TieneCredito ? Math.Max(0, modelo.LimiteCredito) : 0;
        existente.DiasPlazo = modelo.TieneCredito ? Math.Clamp(modelo.DiasPlazo <= 0 ? 30 : modelo.DiasPlazo, 1, 365) : 30;
        existente.ListaPrecioAsignada = Math.Clamp(modelo.ListaPrecioAsignada, 1, 10);
        existente.Activo = modelo.Activo;

        await _db.SaveChangesAsync();
        return existente;
    }

    public async Task CambiarEstadoAsync(int clienteId, bool activo)
    {
        var cliente = await _db.Clientes.FirstOrDefaultAsync(c => c.ClienteID == clienteId);
        if (cliente is null)
            return;

        cliente.Activo = activo;
        await _db.SaveChangesAsync();
    }
}
