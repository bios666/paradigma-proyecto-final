using System.Text;
using System.Text.Json.Serialization;
using StockVentas.Infrastructure.Rutas;

namespace StockVentas.Infrastructure.Almacenamiento;

/// <summary>
/// Guarda y lee el <see cref="Comercio"/> completo en un solo archivo: datos/comercio.json.
/// Escritura segura: primero se escribe el archivo nuevo completo en «comercio.json.tmp» y recién
/// después se reemplaza el original. Si el programa se corta a mitad, el original queda intacto.
/// </summary>
public sealed class RepositorioJson
{
    public const string NombreArchivo = "comercio.json";

    /// <summary>
    /// Se guardan las propiedades marcadas con [JsonInclude] (el estado de cada objeto). Las que solo
    /// se calculan (por ejemplo, PrecioFinal o Total) no se guardan.
    /// </summary>
    public static readonly JsonSerializerOptions Opciones = new()
    {
        WriteIndented = true,
        IgnoreReadOnlyProperties = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly RutasApp _rutas;

    public RepositorioJson(RutasApp rutas)
    {
        _rutas = rutas;
    }

    public string RutaArchivo => Path.Combine(_rutas.CarpetaDatos, NombreArchivo);
    private string RutaTemporal => RutaArchivo + ".tmp";

    /// <summary>True si todavía no existe el archivo de datos (primera vez que se abre el sistema).</summary>
    public bool EsPrimerUso => !File.Exists(RutaArchivo);

    /// <summary>
    /// Lee el comercio. La primera vez devuelve uno vacío. Si el archivo está vacío o dañado lanza
    /// <see cref="AlmacenamientoException"/> y no lo pisa.
    /// </summary>
    public Comercio Cargar()
    {
        lock (_rutas.Candado)
        {
            try
            {
                _rutas.Crear();
                // Un .tmp que quedó de un corte no sirve: el original sigue siendo el válido.
                if (File.Exists(RutaTemporal)) File.Delete(RutaTemporal);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                throw new AlmacenamientoException(
                    "No se pudo acceder a la carpeta donde se guardan los datos del sistema. Revisá que exista y que tengas permiso para escribir en ella.", ex);
            }

            if (EsPrimerUso) return new Comercio();
            return Leer(File.ReadAllBytes(RutaArchivo));
        }
    }

    /// <summary>Convierte el contenido de un archivo en un Comercio (también lo usan las copias de seguridad).</summary>
    public static Comercio Leer(byte[] contenido)
    {
        string problema;
        try
        {
            if (string.IsNullOrWhiteSpace(Encoding.UTF8.GetString(contenido)))
            {
                problema = $"{NombreArchivo}: el archivo está vacío.";
            }
            else
            {
                var comercio = JsonSerializer.Deserialize<Comercio>(contenido, Opciones);
                if (comercio != null) return comercio;
                problema = $"{NombreArchivo}: no contiene datos válidos.";
            }
        }
        catch (JsonException)
        {
            problema = $"{NombreArchivo}: el contenido está dañado.";
        }

        throw new AlmacenamientoException(
            "No se pudieron leer los datos del sistema porque el archivo está vacío o dañado. Podés restaurar la copia de seguridad más reciente.",
            problemas: new[] { problema });
    }

    public void Guardar(Comercio comercio)
    {
        lock (_rutas.Candado)
        {
            try
            {
                Escribir(JsonSerializer.SerializeToUtf8Bytes(comercio, Opciones));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
            {
                throw new AlmacenamientoException(
                    "No se pudieron guardar los cambios, así que no se registró nada. Revisá que el disco tenga espacio y volvé a intentar. Si el problema sigue, cerrá y volvé a abrir el programa.",
                    ex);
            }
        }
    }

    /// <summary>Reemplaza el archivo de datos por otro contenido (lo usa la restauración de copias).</summary>
    internal void Escribir(byte[] contenido)
    {
        _rutas.Crear();
        using (var flujo = new FileStream(RutaTemporal, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            flujo.Write(contenido);
            flujo.Flush(flushToDisk: true);
        }
        File.Move(RutaTemporal, RutaArchivo, overwrite: true);
    }
}
