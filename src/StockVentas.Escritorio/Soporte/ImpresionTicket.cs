using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace StockVentas.Escritorio.Soporte;

/// <summary>
/// Manda un ticket a la impresora. Avalonia no trae impresión propia, así que se usa lo que ofrece
/// cada sistema: en Windows, el verbo «imprimir» sobre un archivo de texto; en Linux y macOS, el
/// comando <c>lp</c> (o <c>lpr</c>) del sistema de impresión CUPS. Se imprime en la impresora predeterminada.
/// </summary>
public static class ImpresionTicket
{
    /// <summary>Qué programa se ejecuta y con qué argumentos para imprimir un archivo.</summary>
    public sealed record Orden(string Programa, IReadOnlyList<string> Argumentos, bool UsaShell, string? Verbo);

    /// <summary>Arma la orden de impresión según el sistema. Es una función pura, así se puede probar sin imprimir.</summary>
    public static Orden ArmarOrden(string rutaArchivo, bool esWindows, Func<string, bool> existePrograma)
    {
        if (esWindows)
            return new Orden(rutaArchivo, Array.Empty<string>(), UsaShell: true, Verbo: "print");

        foreach (var programa in new[] { "lp", "lpr" })
        {
            if (existePrograma(programa))
                return new Orden(programa, new[] { rutaArchivo }, UsaShell: false, Verbo: null);
        }

        throw new ReglaNegocioException(
            "No se encontró el sistema de impresión de esta computadora (CUPS). Instalalo o usá el botón «Guardar» para guardar el ticket.");
    }

    public static async Task Imprimir(string texto)
    {
        var ruta = Path.Combine(Path.GetTempPath(), $"ticket-{Guid.NewGuid():N}.txt");
        // En Windows el Bloc de notas necesita la marca de codificación para mostrar bien las tildes.
        File.WriteAllText(ruta, texto, new UTF8Encoding(OperatingSystem.IsWindows()));

        var orden = ArmarOrden(ruta, OperatingSystem.IsWindows(), ExisteEnPath);
        try
        {
            var info = new ProcessStartInfo
            {
                FileName = orden.Programa,
                UseShellExecute = orden.UsaShell,
                CreateNoWindow = true,
                RedirectStandardError = !orden.UsaShell,
                RedirectStandardOutput = !orden.UsaShell
            };
            if (orden.Verbo != null) info.Verb = orden.Verbo;
            foreach (var argumento in orden.Argumentos) info.ArgumentList.Add(argumento);

            using var proceso = Process.Start(info)
                ?? throw new ReglaNegocioException("No se pudo enviar el ticket a la impresora.");
            if (orden.UsaShell) return; // Windows: la impresión sigue por su cuenta

            using var espera = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            var errores = proceso.StandardError.ReadToEndAsync();
            try
            {
                await proceso.WaitForExitAsync(espera.Token);
            }
            catch (OperationCanceledException)
            {
                try { proceso.Kill(); } catch (InvalidOperationException) { }
                throw new ReglaNegocioException("La impresora tardó demasiado en responder. Revisá que esté prendida y conectada.");
            }

            if (proceso.ExitCode != 0)
            {
                var detalle = (await errores).Trim();
                throw new ReglaNegocioException(
                    "La impresora no aceptó el ticket." + (detalle.Length > 0 ? $" Detalle: {detalle}" : string.Empty));
            }
        }
        catch (Exception ex) when (ex is Win32Exception or IOException or InvalidOperationException)
        {
            throw new ReglaNegocioException(
                "No se pudo enviar el ticket a la impresora. Revisá que haya una impresora predeterminada y que esté conectada.");
        }
        finally
        {
            // En Linux/macOS el trabajo ya quedó en la cola: se borra la copia temporal (tiene datos de la venta).
            if (!orden.UsaShell)
            {
                try { File.Delete(ruta); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        }
    }

    private static bool ExisteEnPath(string programa)
    {
        var path = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        return path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Any(carpeta => File.Exists(Path.Combine(carpeta, programa)));
    }
}
