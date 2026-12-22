using System.Globalization;
using System.Text;

namespace SistemaPOS.Core.Helpers;

public static class BuscadorHelper
{
    private static readonly char[] SeparadoresPalabras =
        [' ', '\t', '\r', '\n', '-', '_', '/', '\\', '.', ',', '(', ')', ':', ';'];

    /// <summary>
    /// Verifica si cada palabra escrita en <paramref name="consulta"/> coincide
    /// con el inicio de alguna palabra en cualquiera de los <paramref name="campos"/>
    /// (sin distinguir mayúsculas ni tildes).
    /// </summary>
    public static bool CoincidePorInicioDePalabra(string? consulta, params string?[] campos)
    {
        if (string.IsNullOrWhiteSpace(consulta))
            return true;

        string consultaNorm = Normalizar(consulta);
        string[] tokens = consultaNorm.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length == 0)
            return true;

        var palabrasCampos = new List<string>();
        foreach (string? campo in campos)
        {
            if (string.IsNullOrWhiteSpace(campo))
                continue;

            string campoNorm = Normalizar(campo);
            string[] palabras = campoNorm.Split(SeparadoresPalabras, StringSplitOptions.RemoveEmptyEntries);
            palabrasCampos.AddRange(palabras);
        }

        if (palabrasCampos.Count == 0)
            return false;

        foreach (string token in tokens)
        {
            bool encontrado = false;
            foreach (string palabra in palabrasCampos)
            {
                if (palabra.StartsWith(token, StringComparison.Ordinal))
                {
                    encontrado = true;
                    break;
                }
            }

            if (!encontrado)
                return false;
        }

        return true;
    }

    private static string Normalizar(string texto)
    {
        string descompuesto = texto.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(descompuesto.Length);

        foreach (char c in descompuesto)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                sb.Append(c);
        }

        return sb.ToString().Normalize(NormalizationForm.FormC);
    }
}
