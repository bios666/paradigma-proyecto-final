namespace StockVentas.Core.Utilidades;

/// <summary>
/// Categorías de los productos: la lista fija (<see cref="ReglasSistema.CategoriasPredeterminadas"/>) y cómo se unifican
/// las que se escribieron a mano antes de que existiera la lista («Embutido» → «Embutidos», «Panaficado» → «Panificados»).
/// </summary>
public static class Categorias
{
    public static IReadOnlyList<string> Predeterminadas => ReglasSistema.CategoriasPredeterminadas;

    /// <summary>
    /// Si la categoría es una de la lista escrita de otra forma (sin acentos, en singular o con una letra de más, de menos
    /// o cambiada), devuelve la de la lista. Si no se parece a ninguna, la deja como está.
    /// </summary>
    public static string Unificar(string categoria)
    {
        var buscada = Raiz(categoria);
        foreach (var predeterminada in Predeterminadas)
        {
            var raiz = Raiz(predeterminada);
            if (raiz == buscada || (raiz.Length >= 5 && Distancia(raiz, buscada) <= 1))
                return predeterminada;
        }
        return categoria.Trim();
    }

    /// <summary>Sin acentos, en minúsculas y sin la «s» del plural.</summary>
    private static string Raiz(string texto)
    {
        var normalizado = Cadenas.Normalizar(texto);
        return normalizado.EndsWith('s') ? normalizado[..^1] : normalizado;
    }

    /// <summary>Cuántas letras hay que agregar, quitar o cambiar para pasar de una palabra a la otra.</summary>
    private static int Distancia(string a, string b)
    {
        var anterior = Enumerable.Range(0, b.Length + 1).ToArray();
        for (var i = 1; i <= a.Length; i++)
        {
            var actual = new int[b.Length + 1];
            actual[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var costo = a[i - 1] == b[j - 1] ? 0 : 1;
                actual[j] = Math.Min(Math.Min(actual[j - 1] + 1, anterior[j] + 1), anterior[j - 1] + costo);
            }
            anterior = actual;
        }
        return anterior[b.Length];
    }
}
