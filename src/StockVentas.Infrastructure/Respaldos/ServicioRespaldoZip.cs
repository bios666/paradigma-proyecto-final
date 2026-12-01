using System.IO.Compression;
using StockVentas.Infrastructure.Almacenamiento;
using StockVentas.Infrastructure.Rutas;

namespace StockVentas.Infrastructure.Respaldos;

/// <summary>
/// Copias de seguridad como archivos .zip con fecha y motivo en el nombre. Se conservan las últimas N.
/// Al restaurar, primero se valida la copia y se guarda una copia del estado actual.
/// </summary>
public sealed class ServicioRespaldoZip : IServicioRespaldo
{
    private readonly RutasApp _rutas;
    private readonly IReloj _reloj;
    private readonly int _copiasAConservar;

    public ServicioRespaldoZip(RutasApp rutas, IReloj reloj, int copiasAConservar = ReglasSistema.CopiasConservadas)
    {
        _rutas = rutas;
        _reloj = reloj;
        _copiasAConservar = copiasAConservar;
    }

    public string CrearRespaldo(string motivo)
    {
        lock (_rutas.Candado)
        {
            try
            {
                Directory.CreateDirectory(_rutas.CarpetaRespaldos);

                var baseNombre = $"{_reloj.Ahora:yyyyMMdd-HHmmss}-{Sanear(motivo)}";
                var nombre = baseNombre + ".zip";
                var contador = 1;
                while (File.Exists(Path.Combine(_rutas.CarpetaRespaldos, nombre)))
                    nombre = $"{baseNombre}-{contador++}.zip";

                var destino = Path.Combine(_rutas.CarpetaRespaldos, nombre);
                var temporal = destino + ".tmp";

                using (var zip = ZipFile.Open(temporal, ZipArchiveMode.Create))
                {
                    foreach (var archivo in Directory.GetFiles(_rutas.CarpetaDatos, "*.json"))
                        zip.CreateEntryFromFile(archivo, Path.GetFileName(archivo), CompressionLevel.Optimal);
                }

                File.Move(temporal, destino);
                Depurar();
                return nombre;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                throw new AlmacenamientoException(
                    "No se pudo crear la copia de seguridad. Revisá que el disco tenga espacio.", ex);
            }
        }
    }

    /// <summary>Crea la copia automática del día, si todavía no se hizo una hoy. Devuelve su nombre o null.</summary>
    public string? CrearRespaldoDiarioSiCorresponde()
    {
        var hoy = _reloj.Ahora.ToString("yyyyMMdd");
        var yaHecha = Listar().Any(r => r.Nombre.StartsWith(hoy, StringComparison.Ordinal) &&
                                        r.Nombre.Contains("-automatico", StringComparison.Ordinal));
        return yaHecha ? null : CrearRespaldo("automatico");
    }

    public IReadOnlyList<InfoRespaldo> Listar()
    {
        lock (_rutas.Candado)
        {
            if (!Directory.Exists(_rutas.CarpetaRespaldos)) return Array.Empty<InfoRespaldo>();

            return Directory.GetFiles(_rutas.CarpetaRespaldos, "*.zip")
                .Select(ruta => new FileInfo(ruta))
                .OrderByDescending(f => f.Name, StringComparer.Ordinal)
                .Select(f => new InfoRespaldo(f.Name, f.LastWriteTime, f.Length))
                .ToList();
        }
    }

    public void Restaurar(string nombre)
    {
        lock (_rutas.Candado)
        {
            if (string.IsNullOrWhiteSpace(nombre) || Path.GetFileName(nombre) != nombre)
                throw new AlmacenamientoException("El nombre de la copia de seguridad no es válido.");

            var ruta = Path.Combine(_rutas.CarpetaRespaldos, nombre);
            if (!File.Exists(ruta))
                throw new AlmacenamientoException("No se encontró la copia de seguridad elegida.");

            var contenido = LeerYValidar(ruta);

            CrearRespaldo("antes-de-restaurar");
            try
            {
                new RepositorioJson(_rutas).Escribir(contenido);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                throw new AlmacenamientoException("No se pudo restaurar la copia de seguridad.", ex);
            }
        }
    }

    /// <summary>Lee comercio.json de la copia y comprueba que se pueda convertir en un Comercio.</summary>
    private static byte[] LeerYValidar(string ruta)
    {
        try
        {
            using var zip = ZipFile.OpenRead(ruta);
            var entrada = zip.GetEntry(RepositorioJson.NombreArchivo)
                ?? throw new AlmacenamientoException($"La copia de seguridad está incompleta: falta {RepositorioJson.NombreArchivo}.");

            using var flujo = entrada.Open();
            using var memoria = new MemoryStream();
            flujo.CopyTo(memoria);
            var bytes = memoria.ToArray();

            try
            {
                RepositorioJson.Leer(bytes);
            }
            catch (AlmacenamientoException)
            {
                throw new AlmacenamientoException($"La copia de seguridad está dañada: {RepositorioJson.NombreArchivo} no se puede leer.");
            }
            return bytes;
        }
        catch (InvalidDataException ex)
        {
            throw new AlmacenamientoException("La copia de seguridad está dañada y no se puede abrir.", ex);
        }
        catch (IOException ex)
        {
            throw new AlmacenamientoException("No se pudo leer la copia de seguridad.", ex);
        }
    }

    private void Depurar()
    {
        var copias = Directory.GetFiles(_rutas.CarpetaRespaldos, "*.zip")
            .OrderByDescending(r => Path.GetFileName(r), StringComparer.Ordinal)
            .Skip(_copiasAConservar);

        foreach (var vieja in copias)
        {
            try { File.Delete(vieja); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static string Sanear(string motivo)
    {
        var limpio = new string(motivo.Select(c => char.IsLetterOrDigit(c) || c == '-' ? c : '-').ToArray());
        return string.IsNullOrWhiteSpace(limpio) ? "manual" : limpio;
    }
}
