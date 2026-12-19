namespace SistemaPOS.Core.Services;

public enum OrigenBusquedaImagen
{
    Jumbo,
    WebBing
}

public sealed class ResultadoImagenProducto
{
    public string Titulo { get; set; } = string.Empty;
    public string UrlMiniatura { get; set; } = string.Empty;
    public string UrlOriginal { get; set; } = string.Empty;
}

public interface IServicioBusquedaImagenesProducto
{
    OrigenBusquedaImagen Origen { get; }
    Task<List<ResultadoImagenProducto>> BuscarAsync(string termino, CancellationToken cancellationToken = default);
}