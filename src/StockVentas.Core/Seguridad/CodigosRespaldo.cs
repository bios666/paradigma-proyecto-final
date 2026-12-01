using System.Security.Cryptography;

namespace StockVentas.Core.Seguridad;

/// <summary>Contraseñas de respaldo del administrador: formato XXXX-XXXX-XXXX, reutilizables.</summary>
public static class CodigosRespaldo
{
    // Sin 0/O ni 1/I para evitar confusiones al copiarlos a mano.
    private const string Alfabeto = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public static IReadOnlyList<string> Generar(int cantidad)
    {
        var codigos = new List<string>(cantidad);
        while (codigos.Count < cantidad)
        {
            var caracteres = new char[12];
            for (var i = 0; i < caracteres.Length; i++)
                caracteres[i] = Alfabeto[RandomNumberGenerator.GetInt32(Alfabeto.Length)];

            var texto = new string(caracteres);
            var codigo = $"{texto[..4]}-{texto[4..8]}-{texto[8..]}";
            if (!codigos.Contains(codigo)) codigos.Add(codigo);
        }
        return codigos;
    }

    /// <summary>Ignora guiones, espacios y mayúsculas/minúsculas.</summary>
    public static string Normalizar(string? codigo) =>
        new string((codigo ?? string.Empty).Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
}
