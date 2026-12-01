using StockVentas.Infrastructure.Rutas;

namespace StockVentas.Escritorio.Soporte;

/// <summary>Registro de errores técnicos (errores.log). Nunca debe provocar un error por sí mismo.</summary>
public static class Registro
{
    private static string? _ruta;

    public static void Configurar(RutasApp rutas) => _ruta = Path.Combine(rutas.Raiz, "errores.log");

    public static void Error(Exception ex)
    {
        try
        {
            if (_ruta == null) return;
            Directory.CreateDirectory(Path.GetDirectoryName(_ruta)!);
            File.AppendAllText(_ruta, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {ex}{Environment.NewLine}{Environment.NewLine}");
        }
        catch (Exception)
        {
            // Si no se puede escribir el registro, se ignora.
        }
    }
}
