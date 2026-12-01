using System.Globalization;
using System.Text.RegularExpressions;

namespace StockVentas.Core.Utilidades;

/// <summary>Lee lo que la persona escribe en un cuadro de texto (montos y cantidades) sin lanzar errores.</summary>
public static class Entradas
{
    private static readonly Regex MilesConPuntos = new(@"^\d{1,3}(\.\d{3})+$", RegexOptions.Compiled);

    /// <summary>
    /// Monto en pesos, no negativo. Acepta «1500», «1500,50», «1500.50», «1.500,50» y «$ 1.500».
    /// </summary>
    public static bool TryMonto(string? texto, out decimal monto)
    {
        monto = 0;
        var t = (texto ?? string.Empty).Trim().Replace("$", string.Empty).Replace(" ", string.Empty);
        if (t.Length == 0) return false;

        if (t.Contains(','))
            t = t.Replace(".", string.Empty).Replace(',', '.');      // 1.500,50 -> 1500.50
        else if (MilesConPuntos.IsMatch(t))
            t = t.Replace(".", string.Empty);                          // 1.500 -> 1500

        return decimal.TryParse(t, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out monto);
    }

    /// <summary>
    /// Fecha escrita como día/mes/año: «31/12/2026», «31-12-2026», «31.12.26» o «1/2/27».
    /// Con dos cifras de año se entiende 20xx (como viene impreso en muchos envases).
    /// </summary>
    public static bool TryFecha(string? texto, out DateTime fecha)
    {
        fecha = default;
        var partes = (texto ?? string.Empty).Trim().Split(new[] { '/', '-', '.', ' ' }, StringSplitOptions.RemoveEmptyEntries);
        if (partes.Length != 3 || partes[2].Length is not (2 or 4)) return false;
        if (!TryEntero(partes[0], out var dia) || !TryEntero(partes[1], out var mes) || !TryEntero(partes[2], out var anio))
            return false;
        if (partes[2].Length == 2) anio += 2000;
        if (mes is < 1 or > 12 || anio < 2000 || dia < 1 || dia > DateTime.DaysInMonth(anio, mes)) return false;

        fecha = new DateTime(anio, mes, dia);
        return true;
    }

    /// <summary>
    /// Número no negativo con coma o punto decimal («250», «250,5» o «0.75»), sin puntos de miles.
    /// Sirve para cantidades (gramos, kg) y porcentajes.
    /// </summary>
    public static bool TryNumero(string? texto, out decimal numero) =>
        decimal.TryParse((texto ?? string.Empty).Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out numero);

    /// <summary>Porcentaje que puede ser negativo («-5», «12,5», «+10»).</summary>
    public static bool TryPorcentaje(string? texto, out decimal porcentaje)
    {
        var t = (texto ?? string.Empty).Trim().Replace(" ", string.Empty).Replace("%", string.Empty);
        var negativo = t.StartsWith('-');
        if (negativo || t.StartsWith('+')) t = t[1..];
        var ok = TryNumero(t, out porcentaje);
        if (negativo) porcentaje = -porcentaje;
        return ok && t.Length > 0;
    }

    /// <summary>
    /// Deja solo números mientras se escribe una cantidad (las letras no entran). Con decimales acepta una sola
    /// coma; el punto se convierte en coma.
    /// </summary>
    public static string SoloNumeros(string? texto, bool conDecimales)
    {
        var resultado = new System.Text.StringBuilder();
        var hayComa = false;
        foreach (var c in texto ?? string.Empty)
        {
            if (char.IsAsciiDigit(c)) resultado.Append(c);
            else if (conDecimales && c is ',' or '.' && !hayComa)
            {
                resultado.Append(',');
                hayComa = true;
            }
        }
        return resultado.ToString();
    }

    /// <summary>Número entero no negativo (solo dígitos).</summary>
    public static bool TryEntero(string? texto, out int valor) =>
        int.TryParse((texto ?? string.Empty).Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out valor);
}
