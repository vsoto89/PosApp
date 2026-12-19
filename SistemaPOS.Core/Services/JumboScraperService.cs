using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using AngleSharp;

namespace SistemaPOS.Core.Services;

public sealed class JumboScraperService : IServicioBusquedaImagenesProducto
{
    private readonly HttpClient _httpClient;

    public OrigenBusquedaImagen Origen => OrigenBusquedaImagen.Jumbo;

    public JumboScraperService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<List<ResultadoImagenProducto>> BuscarAsync(
        string termino,
        CancellationToken cancellationToken = default)
    {
        var resultados = new List<ResultadoImagenProducto>();
        if (string.IsNullOrWhiteSpace(termino))
            return resultados;

        string url = $"https://www.jumbo.cl/busqueda?ft={Uri.EscapeDataString(termino.Trim())}";

        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.TryAddWithoutValidation("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0.0.0 Safari/537.36");
        req.Headers.TryAddWithoutValidation("Accept", "text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8");
        req.Headers.TryAddWithoutValidation("Accept-Language", "es-CL,es;q=0.9,en;q=0.8");

        using var resp = await _httpClient.SendAsync(req, cancellationToken);
        if (!resp.IsSuccessStatusCode)
            return resultados;

        string html = await resp.Content.ReadAsStringAsync(cancellationToken);
        var context = BrowsingContext.New(Configuration.Default);
        var doc = await context.OpenAsync(r => r.Content(html), cancellationToken);

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var script in doc.QuerySelectorAll("script[type='application/ld+json']"))
        {
            string json = script.TextContent?.Trim() ?? string.Empty;
            if (string.IsNullOrEmpty(json))
                continue;

            try
            {
                using var jdoc = JsonDocument.Parse(json);
                ExtraerDeJson(jdoc.RootElement, resultados, seen);
            }
            catch (JsonException)
            {
                // Ignorar bloques JSON-LD malformados de terceros
            }
        }

        if (resultados.Count == 0)
        {
            var matches = Regex.Matches(
                html,
                @"""name""\s*:\s*""([^""]+)""\s*,\s*""url""[^}]+""image""\s*:\s*""([^""]+)""");

            foreach (Match m in matches)
            {
                string nombre = Regex.Unescape(m.Groups[1].Value).Trim();
                string urlImg = NormalizarUrl(Regex.Unescape(m.Groups[2].Value).Trim());

                if (!string.IsNullOrWhiteSpace(nombre) &&
                    !string.IsNullOrWhiteSpace(urlImg) &&
                    seen.Add(urlImg))
                {
                    resultados.Add(new ResultadoImagenProducto
                    {
                        Titulo = nombre,
                        UrlMiniatura = urlImg,
                        UrlOriginal = urlImg
                    });
                }
            }
        }

        return resultados;
    }

    private static void ExtraerDeJson(
        JsonElement elem,
        List<ResultadoImagenProducto> destino,
        HashSet<string> seen)
    {
        if (elem.ValueKind == JsonValueKind.Object)
        {
            if (elem.TryGetProperty("itemListElement", out var items) && items.ValueKind == JsonValueKind.Array)
            {
                foreach (var it in items.EnumerateArray())
                    ExtraerDeJson(it, destino, seen);
                return;
            }

            JsonElement prod = elem.TryGetProperty("item", out var inner) && inner.ValueKind == JsonValueKind.Object
                ? inner
                : elem;

            string nombre = prod.TryGetProperty("name", out var pNombre) ? (pNombre.GetString() ?? string.Empty) : string.Empty;
            string imgUrl = string.Empty;

            if (prod.TryGetProperty("image", out var pImg))
            {
                if (pImg.ValueKind == JsonValueKind.String)
                    imgUrl = pImg.GetString() ?? string.Empty;
                else if (pImg.ValueKind == JsonValueKind.Array)
                    imgUrl = pImg.EnumerateArray().FirstOrDefault().GetString() ?? string.Empty;
            }

            imgUrl = NormalizarUrl(imgUrl);
            if (!string.IsNullOrWhiteSpace(nombre) && !string.IsNullOrWhiteSpace(imgUrl) && seen.Add(imgUrl))
            {
                destino.Add(new ResultadoImagenProducto
                {
                    Titulo = WebUtility.HtmlDecode(nombre.Trim()),
                    UrlMiniatura = imgUrl,
                    UrlOriginal = imgUrl
                });
            }
        }
        else if (elem.ValueKind == JsonValueKind.Array)
        {
            foreach (var child in elem.EnumerateArray())
                ExtraerDeJson(child, destino, seen);
        }
    }

    private static string NormalizarUrl(string url) =>
        url.StartsWith("//", StringComparison.Ordinal) ? "https:" + url : url;
}