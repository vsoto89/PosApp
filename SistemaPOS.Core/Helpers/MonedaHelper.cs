using System.Globalization;
using System.Text.RegularExpressions;

namespace SistemaPOS.Core.Helpers;

public static class MonedaHelper
{
    private static readonly CultureInfo CulturaCl = new("es-CL");

    /// <summary>
    /// Formatea un monto entero en pesos chilenos con separador de miles (ej: 20000 -> "20.000" o "$ 20.000").
    /// </summary>
    public static string Formatear(int monto, bool conSigno = false)
    {
        string formateado = monto.ToString("N0", CulturaCl);
        return conSigno ? $"$ {formateado}" : formateado;
    }

    /// <summary>
    /// Sobrecarga para montos decimales redondeados al entero más cercano.
    /// </summary>
    public static string Formatear(decimal monto, bool conSigno = false)
    {
        int entero = (int)Math.Round(monto, MidpointRounding.AwayFromZero);
        return Formatear(entero, conSigno);
    }

    /// <summary>
    /// Limpia símbolos, puntos, comas o espacios y devuelve un entero (int) listo para cálculos o persistencia.
    /// </summary>
    public static int LimpiarEntero(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return 0;
        }

        string soloNumeros = Regex.Replace(texto, @"[^\d]", string.Empty);
        return int.TryParse(soloNumeros, NumberStyles.Integer, CulturaCl, out int valor)
            ? valor
            : 0;
    }

    /// <summary>
    /// Mantiene compatibilidad si algún cálculo requiere decimal.
    /// </summary>
    public static decimal Limpiar(string? texto)
    {
        return LimpiarEntero(texto);
    }

    /// <summary>
    /// Devuelve el texto formateado con separador de miles para campos de entrada numérica en MAUI.
    /// </summary>
    public static string FormatearEntrada(string? texto, bool permitirVacio = false)
    {
        if (permitirVacio && string.IsNullOrWhiteSpace(texto))
        {
            return string.Empty;
        }

        int valor = LimpiarEntero(texto);
        return valor.ToString("N0", CulturaCl);
    }
}