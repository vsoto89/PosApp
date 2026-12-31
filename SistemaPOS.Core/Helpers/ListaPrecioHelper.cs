using System.Text.Json;
using SistemaPOS.Core.Models;

namespace SistemaPOS.Core.Helpers;

public sealed class PrecioListaItem
{
    public int Numero { get; set; }
    public decimal Precio { get; set; }
    public int CantidadMinima { get; set; }
}

public static class ListaPrecioHelper
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public const int MaxListas = 10;

    public static List<string> ObtenerNombresListas(ConfiguracionPos? config)
    {
        var defecto = new List<string>
        {
            "Público", "Cliente Frecuente", "Mayorista",
            "Lista 4", "Lista 5", "Lista 6", "Lista 7", "Lista 8", "Lista 9", "Lista 10"
        };

        if (config is null || string.IsNullOrWhiteSpace(config.NombresListasPreciosJson))
            return defecto;

        try
        {
            var parsed = JsonSerializer.Deserialize<List<string>>(config.NombresListasPreciosJson, JsonOpts);
            if (parsed is not null && parsed.Count > 0)
            {
                for (int i = 0; i < MaxListas; i++)
                {
                    if (i >= parsed.Count)
                        parsed.Add(defecto[i]);
                    else if (string.IsNullOrWhiteSpace(parsed[i]))
                        parsed[i] = defecto[i];
                }
                return parsed.Take(MaxListas).ToList();
            }
        }
        catch
        {
        }

        return defecto;
    }

    public static List<PrecioListaItem> DeserializarListas(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return [];

        try
        {
            return JsonSerializer.Deserialize<List<PrecioListaItem>>(json, JsonOpts) ?? [];
        }
        catch
        {
            return [];
        }
    }

    public static string SerializarListas(IEnumerable<PrecioListaItem> items)
    {
        var limpias = items
            .Where(x => x.Numero is >= 2 and <= MaxListas && (x.Precio > 0m || x.CantidadMinima > 0))
            .OrderBy(x => x.Numero)
            .ToList();
        return JsonSerializer.Serialize(limpias);
    }

    /// <summary>
    /// Calcula el precio unitario efectivo para un producto en POS considerando:
    /// 1) Oferta activa, 2) Lista asignada al cliente, 3) Escala por cantidad mínima.
    /// Retorna siempre el menor precio válido aplicable (> 0).
    /// </summary>
    public static (decimal PrecioUnitario, string EtiquetaLista) CalcularPrecioEfectivo(
        Producto producto,
        int cantidadEnCarrito,
        Cliente? cliente,
        ConfiguracionPos? config = null)
    {
        decimal mejorPrecio = producto.PrecioVenta;
        var nombres = ObtenerNombresListas(config);
        string etiqueta = nombres[0];

        if (producto.OfertaActiva && producto.PrecioOferta > 0m &&
            (mejorPrecio <= 0m || producto.PrecioOferta < mejorPrecio))
        {
            mejorPrecio = producto.PrecioOferta;
            etiqueta = "Oferta";
        }

        int maxVisibles = config is null ? MaxListas : Math.Clamp(config.CantidadListasPrecios, 1, MaxListas);
        var listas = DeserializarListas(producto.ListasPreciosJson);

        // Lista asignada al cliente (2..maxVisibles)
        int listaCliente = cliente?.ListaPrecioAsignada ?? 1;
        if (listaCliente >= 2 && listaCliente <= maxVisibles)
        {
            var itemCli = listas.FirstOrDefault(l => l.Numero == listaCliente);
            if (itemCli is not null && itemCli.Precio > 0m &&
                (mejorPrecio <= 0m || itemCli.Precio < mejorPrecio))
            {
                mejorPrecio = itemCli.Precio;
                etiqueta = nombres[listaCliente - 1];
            }
        }

        // Escala por cantidad (aplica si CantidadMinima > 0 y cantidadEnCarrito >= CantidadMinima)
        foreach (var l in listas)
        {
            if (l.Numero < 2 || l.Numero > maxVisibles || l.Precio <= 0m || l.CantidadMinima <= 0)
                continue;

            if (cantidadEnCarrito >= l.CantidadMinima && (mejorPrecio <= 0m || l.Precio < mejorPrecio))
            {
                mejorPrecio = l.Precio;
                etiqueta = $"{nombres[l.Numero - 1]} (≥{l.CantidadMinima})";
            }
        }

        return (mejorPrecio, etiqueta);
    }
}
