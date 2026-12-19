using System.Net;
using System.Text.RegularExpressions;

namespace SistemaPOS.Core.Services;

public sealed class BingImageSearchService : IServicioBusquedaImagenesProducto
{
    private readonly HttpClient _httpClient;

    public OrigenBusquedaImagen Origen => OrigenBusquedaImagen.WebBing;

    public BingImageSearchService(HttpClient httpClient)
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

        string query = termino.Trim();
        string urlBing =
            $"https://www.bing.com/images/async?q={Uri.EscapeDataString(query + " chile")}&qft=+filterui:photo+filterui:aspect-square&async=content&first=1&count=36";

        using var req = new HttpRequestMessage(HttpMethod.Get, urlBing);
        req.Headers.TryAddWithoutValidation("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0.0.0 Safari/537.36");
        req.Headers.TryAddWithoutValidation("Accept", "text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8");
        req.Headers.TryAddWithoutValidation("Accept-Language", "es-CL,es;q=0.9,en;q=0.8");

        using var resp = await _httpClient.SendAsync(req, cancellationToken);
        if (!resp.IsSuccessStatusCode)
            return resultados;

        string html = await resp.Content.ReadAsStringAsync(cancellationToken);
        var matches = Regex.Matches(html, @"m=""({[^}]+})""");
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int idx = 1;

        foreach (Match m in matches)
        {
            string jsonItem = WebUtility.HtmlDecode(m.Groups[1].Value);
            string turl = Regex.Match(jsonItem, @"""turl"":""(https?://[^""]+)""").Groups[1].Value;
            string murl = Regex.Match(jsonItem, @"""murl"":""(https?://[^""]+)""").Groups[1].Value;
            string titulo = Regex.Match(jsonItem, @"""t"":""([^""]+)""").Groups[1].Value;

            string miniatura = !string.IsNullOrWhiteSpace(turl) ? turl : murl;
            string original = !string.IsNullOrWhiteSpace(murl) ? murl : miniatura;

            if (!string.IsNullOrWhiteSpace(miniatura) && seen.Add(miniatura))
            {
                resultados.Add(new ResultadoImagenProducto
                {
                    Titulo = string.IsNullOrWhiteSpace(titulo) ? $"{query} - Opción {idx}" : titulo,
                    UrlMiniatura = miniatura,
                    UrlOriginal = original
                });

                idx++;
                if (resultados.Count >= 36)
                    break;
            }
        }

        return resultados;
    }
}