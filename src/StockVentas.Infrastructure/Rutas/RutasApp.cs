namespace StockVentas.Infrastructure.Rutas;

/// <summary>
/// Ubicación de los datos. Por defecto usa la carpeta de datos locales del usuario:
/// Windows: C:\Users\usuario\AppData\Local\StockVentas
/// Linux:   ~/.local/share/StockVentas
/// Queda fuera de la carpeta del programa, así que sobrevive a las actualizaciones.
/// </summary>
public sealed class RutasApp
{
    public string Raiz { get; }
    public string CarpetaDatos => Path.Combine(Raiz, "datos");
    public string CarpetaRespaldos => Path.Combine(Raiz, "respaldos");
    public string ArchivoBloqueo => Path.Combine(Raiz, "bloqueo.lock");

    /// <summary>Candado compartido entre el almacén y los respaldos para no leer y escribir a la vez.</summary>
    public object Candado { get; } = new();

    public RutasApp(string? raizPersonalizada = null)
    {
        Raiz = raizPersonalizada ?? RutaPorDefecto();
    }

    public static string RutaPorDefecto()
    {
        var baseLocal = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrEmpty(baseLocal))
        {
            var perfil = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            baseLocal = Path.Combine(perfil, ".local", "share");
        }
        return Path.Combine(baseLocal, "StockVentas");
    }

    public void Crear()
    {
        Directory.CreateDirectory(CarpetaDatos);
        Directory.CreateDirectory(CarpetaRespaldos);
    }
}
