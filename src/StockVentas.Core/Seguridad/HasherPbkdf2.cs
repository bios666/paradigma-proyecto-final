using System.Security.Cryptography;

namespace StockVentas.Core.Seguridad;

/// <summary>
/// Hash de contraseñas con PBKDF2-SHA256 y sal aleatoria (todo nativo de .NET).
/// Formato guardado: pbkdf2-sha256$iteraciones$sal$hash (Base64).
/// </summary>
public sealed class HasherPbkdf2 : IHasherContrasenas
{
    private const string Prefijo = "pbkdf2-sha256";
    private const int TamanoSal = 16;
    private const int TamanoHash = 32;
    private readonly int _iteraciones;

    public HasherPbkdf2(int iteraciones = 210_000)
    {
        if (iteraciones <= 0) throw new ArgumentOutOfRangeException(nameof(iteraciones));
        _iteraciones = iteraciones;
    }

    public string Hashear(string contrasena)
    {
        var sal = RandomNumberGenerator.GetBytes(TamanoSal);
        var hash = Rfc2898DeriveBytes.Pbkdf2(contrasena, sal, _iteraciones, HashAlgorithmName.SHA256, TamanoHash);
        return $"{Prefijo}${_iteraciones}${Convert.ToBase64String(sal)}${Convert.ToBase64String(hash)}";
    }

    public bool Verificar(string contrasena, string hashGuardado)
    {
        var partes = hashGuardado.Split('$');
        if (partes.Length != 4 || partes[0] != Prefijo) return false;
        if (!int.TryParse(partes[1], out var iteraciones) || iteraciones <= 0) return false;

        try
        {
            var sal = Convert.FromBase64String(partes[2]);
            var esperado = Convert.FromBase64String(partes[3]);
            var calculado = Rfc2898DeriveBytes.Pbkdf2(
                contrasena, sal, iteraciones, HashAlgorithmName.SHA256, esperado.Length);
            return CryptographicOperations.FixedTimeEquals(calculado, esperado);
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
