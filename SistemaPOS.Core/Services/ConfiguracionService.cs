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
        await AppDbContext.AsegurarEsquemaPreciosAsync(_db);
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
        existente.CantidadListasPrecios = Math.Clamp(modelo.CantidadListasPrecios, 1, 10);
        if (!string.IsNullOrWhiteSpace(modelo.NombresListasPreciosJson))
            existente.NombresListasPreciosJson = modelo.NombresListasPreciosJson;
        if (!string.IsNullOrWhiteSpace(modelo.ColoresCategoriasJson))
            existente.ColoresCategoriasJson = modelo.ColoresCategoriasJson;
        if (!string.IsNullOrWhiteSpace(modelo.TarifasDespachoJson))
            existente.TarifasDespachoJson = modelo.TarifasDespachoJson;

        await _db.SaveChangesAsync();
        return existente;
    }

    public async Task GuardarOrdenPosAsync(
        IReadOnlyList<int>? ordenProductos,
        IReadOnlyList<string>? ordenCategorias,
        IReadOnlyList<string>? ordenFamilias,
        bool mostrarGeneralYTodas,
        IReadOnlyDictionary<int, (string Categoria, string Familia, string? CategoriasExtraJson, string? FamiliasPorCategoriaJson)>? asignacionesProductos = null,
        string modoOrdenPos = "Personalizado",
        string? coloresCategoriasJson = null,
        string? ordenProductosPorCategoriaJson = null)
    {
        var config = await _db.ConfiguracionesPos.FirstOrDefaultAsync();
        if (config is null)
        {
            config = new ConfiguracionPos();
            _db.ConfiguracionesPos.Add(config);
        }

        if (!string.IsNullOrWhiteSpace(coloresCategoriasJson))
            config.ColoresCategoriasJson = coloresCategoriasJson;
        if (!string.IsNullOrWhiteSpace(ordenProductosPorCategoriaJson))
            config.OrdenProductosPorCategoriaJson = ordenProductosPorCategoriaJson;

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
                    if (!string.IsNullOrWhiteSpace(asign.CategoriasExtraJson))
                        p.CategoriasExtraJson = asign.CategoriasExtraJson;
                    if (!string.IsNullOrWhiteSpace(asign.FamiliasPorCategoriaJson))
                        p.FamiliasPorCategoriaJson = asign.FamiliasPorCategoriaJson;
                }
            }
        }

        await _db.SaveChangesAsync();
    }

    public async Task RenombrarCategoriaAsync(string antigua, string nueva)
    {
        string ant = antigua.Trim();
        string nue = nueva.Trim();
        if (string.IsNullOrWhiteSpace(ant) || string.IsNullOrWhiteSpace(nue) ||
            string.Equals(ant, nue, StringComparison.OrdinalIgnoreCase))
            return;

        var productos = await _db.Productos.Where(p => p.Estado).ToListAsync();
        foreach (var p in productos)
        {
            if (!p.PerteneceACategoria(ant))
                continue;

            if (string.Equals(p.Categoria?.Trim(), ant, StringComparison.OrdinalIgnoreCase))
            {
                p.Categoria = nue;
            }
            else
            {
                var extras = p.ObtenerCategoriasTodas().Skip(1)
                    .Select(c => string.Equals(c, ant, StringComparison.OrdinalIgnoreCase) ? nue : c)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
                p.CategoriasExtraJson = JsonSerializer.Serialize(extras);
            }

            if (!string.IsNullOrWhiteSpace(p.FamiliasPorCategoriaJson))
            {
                try
                {
                    var mapa = JsonSerializer.Deserialize<Dictionary<string, string>>(p.FamiliasPorCategoriaJson);
                    if (mapa is not null)
                    {
                        var keyAnt = mapa.Keys.FirstOrDefault(k => string.Equals(k, ant, StringComparison.OrdinalIgnoreCase));
                        if (keyAnt is not null)
                        {
                            string val = mapa[keyAnt];
                            mapa.Remove(keyAnt);
                            mapa[nue] = val;
                            p.FamiliasPorCategoriaJson = JsonSerializer.Serialize(mapa);
                        }
                    }
                }
                catch { }
            }
        }

        await _db.SaveChangesAsync();
    }

    public async Task EliminarCategoriaAsync(string categoria)
    {
        string cat = categoria.Trim();
        if (string.IsNullOrWhiteSpace(cat))
            return;

        var productos = await _db.Productos.Where(p => p.Estado).ToListAsync();
        foreach (var p in productos)
        {
            if (p.PerteneceACategoria(cat))
                p.QuitarDeCategoria(cat);
        }

        await _db.SaveChangesAsync();
    }

    public async Task RenombrarFamiliaEnCategoriaAsync(string categoria, string antigua, string nueva)
    {
        string cat = categoria.Trim();
        string ant = antigua.Trim();
        string nue = nueva.Trim();
        if (string.IsNullOrWhiteSpace(cat) || string.IsNullOrWhiteSpace(ant) || string.IsNullOrWhiteSpace(nue))
            return;

        var productos = await _db.Productos.Where(p => p.Estado).ToListAsync();
        foreach (var p in productos)
        {
            if (p.PerteneceACategoria(cat) &&
                string.Equals(p.ObtenerFamiliaEnCategoria(cat)?.Trim(), ant, StringComparison.OrdinalIgnoreCase))
            {
                p.AsignarFamiliaEnCategoria(cat, nue);
            }
        }

        await _db.SaveChangesAsync();
    }

    public async Task EliminarFamiliaEnCategoriaAsync(string categoria, string familia)
    {
        string cat = categoria.Trim();
        string fam = familia.Trim();
        if (string.IsNullOrWhiteSpace(cat) || string.IsNullOrWhiteSpace(fam))
            return;

        var productos = await _db.Productos.Where(p => p.Estado).ToListAsync();
        foreach (var p in productos)
        {
            if (p.PerteneceACategoria(cat) &&
                string.Equals(p.ObtenerFamiliaEnCategoria(cat)?.Trim(), fam, StringComparison.OrdinalIgnoreCase))
            {
                p.AsignarFamiliaEnCategoria(cat, "General");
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
        IReadOnlyDictionary<int, int>? conteoBoletas = null,
        string? categoriaActiva = null)
    {
        string modo = NormalizarModoOrden(config.ModoOrdenPos);
        if (modo == "Alfabetico")
        {
            return productos
                .OrderBy(p => p.Nombre, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }

        if (modo == "MasVendidos")
        {
            return productos
                .OrderByDescending(p => conteoBoletas?.GetValueOrDefault(p.ProductoID, 0) ?? 0)
                .ThenBy(p => p.Nombre, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }

        Dictionary<string, List<int>>? mapaPorCat = null;
        if (!string.IsNullOrWhiteSpace(config.OrdenProductosPorCategoriaJson))
        {
            try
            {
                mapaPorCat = JsonSerializer.Deserialize<Dictionary<string, List<int>>>(config.OrdenProductosPorCategoriaJson);
            }
            catch { }
        }

        bool esVistaGeneral = string.IsNullOrWhiteSpace(categoriaActiva) ||
            string.Equals(categoriaActiva.Trim(), "General", StringComparison.OrdinalIgnoreCase);

        if (esVistaGeneral)
        {
            var catsPresentes = productos
                .SelectMany(p => p.ObtenerCategoriasTodas())
                .Where(c => !string.IsNullOrWhiteSpace(c)
                         && !string.Equals(c, "General", StringComparison.OrdinalIgnoreCase)
                         && !string.Equals(c, "Sin asignar", StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(c => c)
                .ToList();

            var catsOrdenadas = AplicarOrdenStrings(catsPresentes, config.OrdenCategoriasJson);
            var resultado = new List<Producto>(productos.Count);
            var agregados = new HashSet<int>();

            foreach (var cat in catsOrdenadas)
            {
                var deCat = productos
                    .Where(p => !agregados.Contains(p.ProductoID) && p.PerteneceACategoria(cat))
                    .ToList();

                if (deCat.Count == 0)
                    continue;

                var match = mapaPorCat?.FirstOrDefault(kv => string.Equals(kv.Key, cat, StringComparison.OrdinalIgnoreCase));
                var ordenCat = match is { Value.Count: > 0 }
                    ? AplicarOrdenProductos(deCat, JsonSerializer.Serialize(match.Value))
                    : AplicarOrdenProductos(deCat, config.OrdenProductosJson);

                foreach (var p in ordenCat)
                {
                    if (agregados.Add(p.ProductoID))
                        resultado.Add(p);
                }
            }

            var restantes = productos.Where(p => !agregados.Contains(p.ProductoID)).ToList();
            if (restantes.Count > 0)
                resultado.AddRange(AplicarOrdenProductos(restantes, config.OrdenProductosJson));

            return resultado;
        }

        if (mapaPorCat is not null && !string.IsNullOrWhiteSpace(categoriaActiva))
        {
            var match = mapaPorCat.FirstOrDefault(kv => string.Equals(kv.Key, categoriaActiva.Trim(), StringComparison.OrdinalIgnoreCase));
            if (match.Value is { Count: > 0 })
                return AplicarOrdenProductos(productos, JsonSerializer.Serialize(match.Value));
        }

        return AplicarOrdenProductos(productos, config.OrdenProductosJson);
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
