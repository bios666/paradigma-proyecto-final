using StockVentas.Infrastructure.Rutas;

namespace StockVentas.Infrastructure.Almacenamiento;

/// <summary>
/// Impide abrir dos ventanas del programa a la vez sobre los mismos datos.
/// Mantiene abierto un archivo de bloqueo mientras el programa está en ejecución.
/// </summary>
public sealed class BloqueoInstancia : IDisposable
{
    private readonly FileStream _flujo;

    private BloqueoInstancia(FileStream flujo)
    {
        _flujo = flujo;
    }

    /// <summary>Devuelve el bloqueo, o null si ya hay otra instancia abierta.</summary>
    public static BloqueoInstancia? Intentar(RutasApp rutas)
    {
        Directory.CreateDirectory(rutas.Raiz);
        try
        {
            var flujo = new FileStream(rutas.ArchivoBloqueo, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            return new BloqueoInstancia(flujo);
        }
        catch (IOException)
        {
            return null;
        }
    }

    public void Dispose() => _flujo.Dispose();
}
