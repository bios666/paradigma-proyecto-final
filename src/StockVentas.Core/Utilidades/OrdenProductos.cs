using System.Globalization;
using System.Text.RegularExpressions;

namespace StockVentas.Core.Utilidades;

/// <summary>
/// Orden de la lista de productos: alfabético y, si dos productos se llaman igual salvo por la medida del envase,
/// de la medida menor a la mayor. Por ejemplo: «Coca Cola 500 Ml», «Coca Cola 1.5 Lts», «Coca Cola 2.25 Lts»,
/// «Coca Cola 3 Lts», «Coca Cola Retornable 1.5 Lts». Los números se comparan como números («x 4» antes que «x 12»).
/// </summary>
public sealed class OrdenProductos : IComparer<string>
{
    public static readonly OrdenProductos Instancia = new();

    // Una medida: un número y su unidad (ml, cc, l, lt, lts, litro(s), g, gr, grs, gramo(s), kg, kgs, kilo(s)).
    private static readonly Regex Medida = new(
        @"(?<![\p{L}\d.,])(?<valor>\d+(?:[.,]\d+)?)\s*(?<unidad>litros|litro|lts|lt|l|ml|cc|cm3|kilos|kilo|kgs|kg|gramos|gramo|grs|gr|g)(?![\p{L}\d])\.?",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex Trozos = new(@"\d+|\D+", RegexOptions.Compiled);

    private OrdenProductos() { }

    public int Compare(string? a, string? b)
    {
        var x = Separar(a);
        var y = Separar(b);

        var porNombre = CompararNatural(x.Nombre, y.Nombre);
        if (porNombre != 0) return porNombre;

        // Mismo nombre: primero el que no tiene medida; después, por tipo de medida (peso o volumen) y de menor a mayor.
        var porTipo = x.Tipo.CompareTo(y.Tipo);
        if (porTipo != 0) return porTipo;
        var porMedida = x.Valor.CompareTo(y.Valor);
        if (porMedida != 0) return porMedida;

        return CompararNatural(Cadenas.Normalizar(a), Cadenas.Normalizar(b));
    }

    private enum TipoMedida { Ninguna, Peso, Volumen }

    /// <summary>Separa la descripción en el nombre (sin la medida) y la medida pasada a gramos o mililitros.</summary>
    private static (string Nombre, TipoMedida Tipo, decimal Valor) Separar(string? descripcion)
    {
        var texto = Cadenas.Normalizar(descripcion);
        var medidas = Medida.Matches(texto);
        if (medidas.Count == 0) return (texto, TipoMedida.Ninguna, 0m);

        var medida = medidas[^1]; // si hay varias, la última (la del envase)
        var valor = decimal.Parse(medida.Groups["valor"].Value.Replace(',', '.'), CultureInfo.InvariantCulture);
        var (tipo, factor) = medida.Groups["unidad"].Value.ToLowerInvariant() switch
        {
            "ml" or "cc" or "cm3" => (TipoMedida.Volumen, 1m),
            "l" or "lt" or "lts" or "litro" or "litros" => (TipoMedida.Volumen, 1000m),
            "kg" or "kgs" or "kilo" or "kilos" => (TipoMedida.Peso, 1000m),
            _ => (TipoMedida.Peso, 1m)
        };
        var nombre = Regex.Replace(texto.Remove(medida.Index, medida.Length), @"\s+", " ").Trim();
        return (nombre, tipo, valor * factor);
    }

    /// <summary>Compara por trozos: el texto alfabéticamente y los números por su valor.</summary>
    private static int CompararNatural(string a, string b)
    {
        var trozosA = Trozos.Matches(a);
        var trozosB = Trozos.Matches(b);
        for (var i = 0; i < Math.Min(trozosA.Count, trozosB.Count); i++)
        {
            var ta = trozosA[i].Value;
            var tb = trozosB[i].Value;
            int resultado;
            if (char.IsAsciiDigit(ta[0]) && char.IsAsciiDigit(tb[0]))
            {
                // Sin pasarlos a número (podrían ser muy largos): más cifras = número mayor.
                var na = ta.TrimStart('0');
                var nb = tb.TrimStart('0');
                resultado = na.Length != nb.Length ? na.Length.CompareTo(nb.Length) : string.CompareOrdinal(na, nb);
                if (resultado == 0) resultado = ta.Length.CompareTo(tb.Length);
            }
            else
            {
                resultado = string.CompareOrdinal(ta, tb);
            }
            if (resultado != 0) return resultado;
        }
        return trozosA.Count.CompareTo(trozosB.Count);
    }
}
