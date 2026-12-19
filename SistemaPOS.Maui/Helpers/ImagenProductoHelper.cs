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
}