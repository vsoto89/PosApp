using System.Text;
using System.Text.RegularExpressions;

namespace SistemaPOS.Core.Helpers;

public static class RutHelper
{
    public static string Limpiar(string? rut)
    {
        if (string.IsNullOrWhiteSpace(rut))
            return string.Empty;

        var sb = new StringBuilder(10);
        foreach (char c in rut.Trim().ToUpperInvariant())
        {
            if (char.IsDigit(c) || c == 'K')
                sb.Append(c);
        }

        string limpio = sb.ToString();
        return limpio.Length > 9 ? limpio[..9] : limpio;
    }

    /// <summary>
    /// Formatea en vivo mientras el usuario escribe: XX.XXX.XXX-Y (máx 9 caracteres útiles).
    /// </summary>
    public static string FormatearEnVivo(string? texto)
    {
        string limpio = Limpiar(texto);
        if (limpio.Length == 0)
            return string.Empty;

        if (limpio.Length == 1)
            return limpio;

        string cuerpo = limpio[..^1];
        char dv = limpio[^1];

        var sb = new StringBuilder();
        int contador = 0;
        for (int i = cuerpo.Length - 1; i >= 0; i--)
        {
            if (contador > 0 && contador % 3 == 0)
                sb.Insert(0, '.');

            sb.Insert(0, cuerpo[i]);
            contador++;
        }

        sb.Append('-').Append(dv);
        return sb.ToString();
    }

    public static bool EsValido(string? rut)
    {
        string limpio = Limpiar(rut);
        if (limpio.Length < 8 || limpio.Length > 9)
            return false;

        string cuerpo = limpio[..^1];
        char dvIngresado = limpio[^1];

        if (!cuerpo.All(char.IsDigit))
            return false;

        int suma = 0;
        int multiplicador = 2;
        for (int i = cuerpo.Length - 1; i >= 0; i--)
        {
            suma += (cuerpo[i] - '0') * multiplicador;
            multiplicador = multiplicador == 7 ? 2 : multiplicador + 1;
        }

        int resto = 11 - (suma % 11);
        char dvEsperado = resto switch
        {
            11 => '0',
            10 => 'K',
            _ => (char)('0' + resto)
        };

        return dvIngresado == dvEsperado;
    }

    public static string FormatearTelefonoEnVivo(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
            return string.Empty;

        var sb = new StringBuilder(16);
        foreach (char c in texto)
        {
            if (char.IsDigit(c) || c == ' ' || (c == '+' && sb.Length == 0))
                sb.Append(c);

            if (sb.Length >= 16)
                break;
        }

        return sb.ToString();
    }

    public static bool EsEmailValido(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
            return true;

        return Regex.IsMatch(
            email.Trim(),
            @"^[^@\s]+@[^@\s]+\.[^@\s]+$",
            RegexOptions.IgnoreCase);
    }
}
