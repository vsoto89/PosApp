using System.Text.Json;

namespace SistemaPOS.Core.Helpers;

public sealed class TarifaDespachoComuna
{
    public string Comuna { get; set; } = string.Empty;
    public int Costo { get; set; }
    public bool Habilitada { get; set; } = true;
}

public static class DespachoHelper
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public static List<TarifaDespachoComuna> DeserializarTarifas(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return [];

        try
        {
            return (JsonSerializer.Deserialize<List<TarifaDespachoComuna>>(json, JsonOpts) ?? [])
                .Where(t => !string.IsNullOrWhiteSpace(t.Comuna))
                .OrderBy(t => t.Comuna)
                .ToList();
        }
        catch
        {
            return [];
        }
    }

    public static string SerializarTarifas(IEnumerable<TarifaDespachoComuna> tarifas)
    {
        var limpias = tarifas
            .Where(t => !string.IsNullOrWhiteSpace(t.Comuna))
            .Select(t => new TarifaDespachoComuna
            {
                Comuna = t.Comuna.Trim(),
                Costo = Math.Max(0, t.Costo),
                Habilitada = t.Habilitada
            })
            .GroupBy(t => t.Comuna, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .OrderBy(t => t.Comuna)
            .ToList();

        return JsonSerializer.Serialize(limpias);
    }

    public static TarifaDespachoComuna? BuscarPorComuna(string? json, string? comuna)
    {
        if (string.IsNullOrWhiteSpace(comuna))
            return null;

        string target = comuna.Trim();
        return DeserializarTarifas(json)
            .FirstOrDefault(t => string.Equals(t.Comuna, target, StringComparison.OrdinalIgnoreCase));
    }
}
