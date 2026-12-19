using System.Text.RegularExpressions;
using Microsoft.Maui.Storage;

namespace SistemaPOS.Maui.Helpers;

public static class ImagenProductoHelper
{
    public static string ObtenerCarpetaImagenes()
    {
        string carpeta = Path.Combine(FileSystem.AppDataDirectory, "ImagenesProductos");
        Directory.CreateDirectory(carpeta);
        return carpeta;
    }

    public static string? ResolverRutaLocal(string? imagenArchivo)
    {
        if (string.IsNullOrWhiteSpace(imagenArchivo))
            return null;

        string limpia = Path.GetFileName(imagenArchivo.Trim());
        string ruta = Path.Combine(ObtenerCarpetaImagenes(), limpia);
        return File.Exists(ruta) ? ruta : null;
    }

    public static string ConstruirNombreArchivo(string? codigoBarra, string nombreProducto)
    {
        string cleanCodigo = Regex.Replace(codigoBarra ?? string.Empty, @"[\\/:*?""<>|]", "").Trim();
        if (!string.IsNullOrWhiteSpace(cleanCodigo))
            return $"{cleanCodigo}.jpg";

        string cleanNombre = Regex.Replace(nombreProducto, @"[\\/:*?""<>|]", "").Trim().Replace(' ', '_');
        return $"{cleanNombre}_{DateTime.UtcNow.Ticks % 10000}.jpg";
    }

    public static async Task<string?> DescargarYGuardarDesdeUrlAsync(
        HttpClient httpClient,
        string urlImagen,
        string? codigoBarra,
        string nombreProducto,
        CancellationToken cancellationToken = default)
    {
        byte[] data = await httpClient.GetByteArrayAsync(urlImagen, cancellationToken);
        if (data.Length < 400)
            return null;

        string nombreDestino = ConstruirNombreArchivo(codigoBarra, nombreProducto);
        string carpeta = ObtenerCarpetaImagenes();
        string rutaDestino = Path.Combine(carpeta, nombreDestino);
        string rutaTemporal = Path.Combine(carpeta, $"{nombreDestino}.{Guid.NewGuid():N}.tmp");

        await using (var fs = new FileStream(rutaTemporal, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            await fs.WriteAsync(data, cancellationToken);
        }

        const int maxIntentos = 3;
        for (int intento = 1; intento <= maxIntentos; intento++)
        {
            try
            {
                File.Move(rutaTemporal, rutaDestino, overwrite: true);
                return nombreDestino;
            }
            catch (IOException) when (intento < maxIntentos)
            {
                await Task.Delay(80, cancellationToken);
            }
        }

        return null;
    }
}