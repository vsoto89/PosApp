using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SistemaPOS.Core.Data;
using SistemaPOS.Core.Models;

namespace SistemaPOS.Core.Services;

public sealed record ItemOrdenPosInfo(
    string Clave,
    int? ProductoID,
    string Nombre,
    string Subtitulo,
    int VentasDistintas);

public sealed class ConfiguracionService
{
    private readonly AppDbContext _db;

    public ConfiguracionService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<ConfiguracionPos> ObtenerConfiguracionAsync()
    {
        var config = await _db.ConfiguracionesPos.AsNoTracking().FirstOrDefaultAsync();
        if (config is not null)
            return config;

        config = new ConfiguracionPos();
        _db.ConfiguracionesPos.Add(config);
        await _db.SaveChangesAsync();
        return config;
    }

    public async Task<ConfiguracionPos> GuardarConfiguracionAsync(ConfiguracionPos modelo)
    {
        var existente = await _db.ConfiguracionesPos.FirstOrDefaultAsync();
        if (existente is null)
        {
            _db.ConfiguracionesPos.Add(modelo);
            await _db.SaveChangesAsync();
            return modelo;
        }

        existente.OrdenProductosJson = modelo.OrdenProductosJson ?? "[]";
        existente.OrdenCategoriasJson = modelo.OrdenCategoriasJson ?? "[]";
        existente.OrdenFamiliasJson = modelo.OrdenFamiliasJson ?? "[]";
        existente.ModoOrdenPos = NormalizarModoOrden(modelo.ModoOrdenPos);
        existente.MostrarGeneralYTodasPos = modelo.MostrarGeneralYTodasPos;

        existente.NombreFantasia = modelo.NombreFantasia?.Trim() ?? string.Empty;
        existente.RazonSocial = modelo.RazonSocial?.Trim() ?? string.Empty;
        existente.RutEmpresa = modelo.RutEmpresa?.Trim() ?? string.Empty;
        existente.Giro = modelo.Giro?.Trim() ?? string.Empty;
        existente.Direccion = modelo.Direccion?.Trim() ?? string.Empty;
        existente.ComunaCiudad = modelo.ComunaCiudad?.Trim() ?? string.Empty;
        existente.Telefono = modelo.Telefono?.Trim() ?? string.Empty;
        existente.EmailContacto = modelo.EmailContacto?.Trim() ?? string.Empty;
        existente.MensajePieTicket = modelo.MensajePieTicket?.Trim() ?? string.Empty;
        existente.AnchoTicketMm = modelo.AnchoTicketMm is 58 or 80 ? modelo.AnchoTicketMm : 80;
        existente.ImprimirAutomatico = modelo.ImprimirAutomatico;
        existente.MostrarRutEnTicket = modelo.MostrarRutEnTicket;

        existente.PorcentajeIva = Math.Clamp(modelo.PorcentajeIva, 0, 50);
        existente.StockBajoUnidades = Math.Max(0, modelo.StockBajoUnidades);
        existente.StockBajoGramos = Math.Max(0, modelo.StockBajoGramos);
        existente.HorasTurnoPorDefecto = Math.Clamp(modelo.HorasTurnoPorDefecto, 1, 24);
        existente.PermitirVenderSinStock = modelo.PermitirVenderSinStock;

        await _db.SaveChangesAsync();
        return existente;
    }

    public async Task GuardarOrdenPosAsync(
        IReadOnlyList<int>? ordenProductos,
        IReadOnlyList<string>? ordenCategorias,
        IReadOnlyList<string>? ordenFamilias,
        bool mostrarGeneralYTodas,
        IReadOnlyDictionary<int, (string Categoria, string Familia)>? asignacionesProductos = null,
        string modoOrdenPos = "Personalizado")
    {
        var config = await _db.ConfiguracionesPos.FirstOrDefaultAsync();
        if (config is null)
        {
            config = new ConfiguracionPos();
            _db.ConfiguracionesPos.Add(config);
        }

        if (ordenProductos is not null)
            config.OrdenProductosJson = JsonSerializer.Serialize(ordenProductos);

        if (ordenCategorias is not null)
            config.OrdenCategoriasJson = JsonSerializer.Serialize(ordenCategorias);

        if (ordenFamilias is not null)
            config.OrdenFamiliasJson = JsonSerializer.Serialize(ordenFamilias);

        config.ModoOrdenPos = NormalizarModoOrden(modoOrdenPos);
        config.MostrarGeneralYTodasPos = mostrarGeneralYTodas;

        if (asignacionesProductos is { Count: > 0 })
        {
            var ids = asignacionesProductos.Keys.ToList();
            var productos = await _db.Productos
                .Where(p => ids.Contains(p.ProductoID))
                .ToListAsync();

            foreach (var p in productos)
            {
                if (asignacionesProductos.TryGetValue(p.ProductoID, out var asign))
                {
                    p.Categoria = asign.Categoria;
                    p.Familia = asign.Familia;
                }
            }
        }

        await _db.SaveChangesAsync();
    }

    public async Task<Dictionary<int, int>> ObtenerConteoBoletasPorProductoAsync()
    {
        var conteos = await _db.VentaDetalles
            .AsNoTracking()
            .Where(d => d.Venta != null && d.Venta.Estado == "Emitido")
            .GroupBy(d => d.ProductoID)
            .Select(g => new
            {
                ProductoID = g.Key,
                BoletasDistintas = g.Select(x => x.VentaID).Distinct().Count()
            })
            .ToListAsync();

        return conteos.ToDictionary(x => x.ProductoID, x => x.BoletasDistintas);
    }

    public async Task<List<ItemOrdenPosInfo>> ObtenerItemsOrdenProductosAsync(ConfiguracionPos config)
    {
        var productos = await _db.Productos
            .AsNoTracking()
            .Where(p => p.Estado)
            .OrderBy(p => p.Nombre)
            .ToListAsync();

        var conteos = await ObtenerConteoBoletasPorProductoAsync();
        var ordenados = AplicarOrdenProductos(productos, config.OrdenProductosJson);

        return ordenados
            .Select(p => new ItemOrdenPosInfo(
                p.ProductoID.ToString(),
                p.ProductoID,
                p.Nombre,
                $"{p.Categoria} / {p.Familia}",
                conteos.GetValueOrDefault(p.ProductoID, 0)))
            .ToList();
    }

    public async Task<List<ItemOrdenPosInfo>> ObtenerItemsOrdenCategoriasAsync(ConfiguracionPos config)
    {
        var productos = await _db.Productos
            .AsNoTracking()
            .Where(p => p.Estado && !string.IsNullOrWhiteSpace(p.Categoria))
            .ToListAsync();

        var conteosProd = await ObtenerConteoBoletasPorProductoAsync();
        var categorias = productos
            .Select(p => p.Categoria.Trim())
            .Where(c => !string.IsNullOrWhiteSpace(c) && !string.Equals(c, "General", StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(c => c)
            .ToList();

        var ordenadas = AplicarOrdenStrings(categorias, config.OrdenCategoriasJson);

        return ordenadas.Select(cat =>
        {
            var prodsCat = productos.Where(p => string.Equals(p.Categoria.Trim(), cat, StringComparison.OrdinalIgnoreCase)).ToList();
            int sumaBoletas = prodsCat.Sum(p => conteosProd.GetValueOrDefault(p.ProductoID, 0));
            return new ItemOrdenPosInfo(cat, null, cat, $"{prodsCat.Count} producto(s)", sumaBoletas);
        }).ToList();
    }

    public async Task<List<ItemOrdenPosInfo>> ObtenerItemsOrdenFamiliasAsync(ConfiguracionPos config)
    {
        var productos = await _db.Productos
            .AsNoTracking()
            .Where(p => p.Estado && !string.IsNullOrWhiteSpace(p.Familia))
            .ToListAsync();

        var conteosProd = await ObtenerConteoBoletasPorProductoAsync();
        var familias = productos
            .Select(p => p.Familia.Trim())
            .Where(f => !string.IsNullOrWhiteSpace(f) && !string.Equals(f, "Todas", StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(f => f)
            .ToList();

        var ordenadas = AplicarOrdenStrings(familias, config.OrdenFamiliasJson);

        return ordenadas.Select(fam =>
        {
            var prodsFam = productos.Where(p => string.Equals(p.Familia.Trim(), fam, StringComparison.OrdinalIgnoreCase)).ToList();
            int sumaBoletas = prodsFam.Sum(p => conteosProd.GetValueOrDefault(p.ProductoID, 0));
            return new ItemOrdenPosInfo(fam, null, fam, $"{prodsFam.Count} producto(s)", sumaBoletas);
        }).ToList();
    }

    public static string NormalizarModoOrden(string? modo)
    {
        if (string.Equals(modo, "Alfabetico", StringComparison.OrdinalIgnoreCase))
            return "Alfabetico";
        if (string.Equals(modo, "MasVendidos", StringComparison.OrdinalIgnoreCase))
            return "MasVendidos";
        return "Personalizado";
    }

    public static List<Producto> AplicarOrdenProductosPorModo(
        List<Producto> productos,
        ConfiguracionPos config,
        IReadOnlyDictionary<int, int>? conteoBoletas = null)
    {
        return NormalizarModoOrden(config.ModoOrdenPos) switch
        {
            "Alfabetico" => productos
                .OrderBy(p => p.Nombre, StringComparer.CurrentCultureIgnoreCase)
                .ToList(),
            "MasVendidos" => productos
                .OrderByDescending(p => conteoBoletas?.GetValueOrDefault(p.ProductoID, 0) ?? 0)
                .ThenBy(p => p.Nombre, StringComparer.CurrentCultureIgnoreCase)
                .ToList(),
            _ => AplicarOrdenProductos(productos, config.OrdenProductosJson)
        };
    }

    public static List<string> AplicarOrdenCategoriasPorModo(
        List<string> categorias,
        ConfiguracionPos config,
        IReadOnlyList<Producto>? todosProductos = null,
        IReadOnlyDictionary<int, int>? conteoBoletas = null)
    {
        return NormalizarModoOrden(config.ModoOrdenPos) switch
        {
            "Alfabetico" => categorias
                .OrderBy(c => c, StringComparer.CurrentCultureIgnoreCase)
                .ToList(),
            "MasVendidos" => categorias
                .OrderByDescending(cat => todosProductos?
                    .Where(p => string.Equals(p.Categoria?.Trim(), cat, StringComparison.OrdinalIgnoreCase))
                    .Sum(p => conteoBoletas?.GetValueOrDefault(p.ProductoID, 0) ?? 0) ?? 0)
                .ThenBy(c => c, StringComparer.CurrentCultureIgnoreCase)
                .ToList(),
            _ => AplicarOrdenStrings(categorias, config.OrdenCategoriasJson)
        };
    }

    public static List<string> AplicarOrdenFamiliasPorModo(
        List<string> familias,
        ConfiguracionPos config,
        IReadOnlyList<Producto>? todosProductos = null,
        IReadOnlyDictionary<int, int>? conteoBoletas = null)
    {
        return NormalizarModoOrden(config.ModoOrdenPos) switch
        {
            "Alfabetico" => familias
                .OrderBy(f => f, StringComparer.CurrentCultureIgnoreCase)
                .ToList(),
            "MasVendidos" => familias
                .OrderByDescending(fam => todosProductos?
                    .Where(p => string.Equals(p.Familia?.Trim(), fam, StringComparison.OrdinalIgnoreCase))
                    .Sum(p => conteoBoletas?.GetValueOrDefault(p.ProductoID, 0) ?? 0) ?? 0)
                .ThenBy(f => f, StringComparer.CurrentCultureIgnoreCase)
                .ToList(),
            _ => AplicarOrdenStrings(familias, config.OrdenFamiliasJson)
        };
    }

    public static List<Producto> AplicarOrdenProductos(List<Producto> productos, string? ordenJson)
    {
        var ids = DeserializarLista<int>(ordenJson);
        if (ids.Count == 0)
            return productos;

        var indice = new Dictionary<int, int>(ids.Count);
        for (int i = 0; i < ids.Count; i++)
            indice.TryAdd(ids[i], i);

        return productos
            .OrderBy(p => indice.TryGetValue(p.ProductoID, out int pos) ? pos : int.MaxValue)
            .ThenBy(p => p.Nombre)
            .ToList();
    }

    public static List<string> AplicarOrdenStrings(List<string> valores, string? ordenJson)
    {
        var orden = DeserializarLista<string>(ordenJson);
        if (orden.Count == 0)
            return valores;

        var indice = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < orden.Count; i++)
            indice.TryAdd(orden[i], i);

        return valores
            .OrderBy(v => indice.TryGetValue(v, out int pos) ? pos : int.MaxValue)
            .ThenBy(v => v)
            .ToList();
    }

    private static List<T> DeserializarLista<T>(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return [];

        try
        {
            return JsonSerializer.Deserialize<List<T>>(json) ?? [];
        }
        catch
        {
            return [];
        }
    }
}
