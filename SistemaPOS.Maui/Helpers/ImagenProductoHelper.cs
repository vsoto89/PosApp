using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Storage;
#if WINDOWS
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;
#endif

namespace SistemaPOS.Maui.Helpers;

public static class ImagenProductoHelper
{
    private readonly record struct CacheEntry(DateTime LastWriteUtc, byte[] Bytes);

    private static readonly ConcurrentDictionary<(string Ruta, int MaxPx), CacheEntry> CacheMiniaturas = new();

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

    /// <summary>
    /// Crea un ImageSource desde disco sin bloquear el archivo y, en Windows,
    /// reescala la imagen con interpolación Fant al tamaño objetivo para evitar
    /// el pixelado del muestreo bilineal de WinUI 3.
    /// </summary>
    public static ImageSource? CrearImageSource(string? imagenArchivo, int? maxDimensionPx = null)
    {
        string? ruta = ResolverRutaLocal(imagenArchivo);
        if (ruta is null)
            return null;

        byte[] bytes = ObtenerBytesParaMostrar(ruta, maxDimensionPx);
        return ImageSource.FromStream(() => new MemoryStream(bytes, writable: false));
    }

    public static void InvalidarCache(string? imagenArchivo)
    {
        string? ruta = ResolverRutaLocal(imagenArchivo);
        if (ruta is null)
            return;

        foreach (var key in CacheMiniaturas.Keys)
        {
            if (string.Equals(key.Ruta, ruta, StringComparison.OrdinalIgnoreCase))
                CacheMiniaturas.TryRemove(key, out _);
        }
    }

    private static byte[] ObtenerBytesParaMostrar(string ruta, int? maxDimensionPx)
    {
        int maxPx = maxDimensionPx is > 0 ? maxDimensionPx.Value : 0;
        DateTime lastWriteUtc = File.GetLastWriteTimeUtc(ruta);
        var key = (ruta, maxPx);

        if (CacheMiniaturas.TryGetValue(key, out var cached) && cached.LastWriteUtc == lastWriteUtc)
            return cached.Bytes;

        byte[] originales = File.ReadAllBytes(ruta);
        byte[] resultado = originales;

#if WINDOWS
        if (maxPx > 0)
        {
            try
            {
                resultado = RedimensionarConFantWindows(originales, (uint)maxPx);
            }
            catch
            {
                resultado = originales;
            }
        }
#endif

        CacheMiniaturas[key] = new CacheEntry(lastWriteUtc, resultado);
        return resultado;
    }

#if WINDOWS
    private static byte[] RedimensionarConFantWindows(byte[] originales, uint maxDimensionPx)
    {
        return Task.Run(async () =>
        {
            using var inStream = new InMemoryRandomAccessStream();
            await inStream.WriteAsync(originales.AsBuffer());
            inStream.Seek(0);

            var decoder = await BitmapDecoder.CreateAsync(inStream);
            uint srcWidth = decoder.PixelWidth;
            uint srcHeight = decoder.PixelHeight;

            if (srcWidth == 0 || srcHeight == 0)
                return originales;

            uint maxSrc = Math.Max(srcWidth, srcHeight);
            if (maxSrc <= maxDimensionPx)
                return originales;

            double escala = (double)maxDimensionPx / maxSrc;
            uint dstWidth = Math.Max(1u, (uint)Math.Round(srcWidth * escala));
            uint dstHeight = Math.Max(1u, (uint)Math.Round(srcHeight * escala));

            var transform = new BitmapTransform
            {
                ScaledWidth = dstWidth,
                ScaledHeight = dstHeight,
                InterpolationMode = BitmapInterpolationMode.Fant
            };

            var pixelData = await decoder.GetPixelDataAsync(
                BitmapPixelFormat.Bgra8,
                BitmapAlphaMode.Premultiplied,
                transform,
                ExifOrientationMode.RespectExifOrientation,
                ColorManagementMode.ColorManageToSRgb);

            byte[] pixels = pixelData.DetachPixelData();

            using var outStream = new InMemoryRandomAccessStream();
            var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, outStream);
            encoder.SetPixelData(
                BitmapPixelFormat.Bgra8,
                BitmapAlphaMode.Premultiplied,
                dstWidth,
                dstHeight,
                decoder.DpiX,
                decoder.DpiY,
                pixels);
            await encoder.FlushAsync();

            var reader = new DataReader(outStream.GetInputStreamAt(0));
            uint length = (uint)outStream.Size;
            await reader.LoadAsync(length);
            byte[] encoded = new byte[length];
            reader.ReadBytes(encoded);
            return encoded;
        }).GetAwaiter().GetResult();
    }
#endif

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
                InvalidarCache(nombreDestino);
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
