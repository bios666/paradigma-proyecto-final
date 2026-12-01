namespace StockVentas.Tests.Apoyo;

public sealed class RelojFalso : IReloj
{
    public DateTime Ahora { get; set; }
    public RelojFalso(DateTime inicio) { Ahora = inicio; }
    public void Avanzar(TimeSpan tiempo) => Ahora += tiempo;
}

public sealed class RespaldoFalso : IServicioRespaldo
{
    public List<string> Motivos { get; } = new();
    public string CrearRespaldo(string motivo) { Motivos.Add(motivo); return motivo + ".zip"; }
    public IReadOnlyList<InfoRespaldo> Listar() => Array.Empty<InfoRespaldo>();
    public void Restaurar(string nombre) { }
}

/// <summary>Carpeta temporal que se borra al terminar la prueba.</summary>
public sealed class CarpetaTemporal : IDisposable
{
    public string Ruta { get; } = Path.Combine(Path.GetTempPath(), "stockventas-tests-" + Guid.NewGuid().ToString("N"));

    public CarpetaTemporal() { Directory.CreateDirectory(Ruta); }

    public void Dispose()
    {
        try { Directory.Delete(Ruta, true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
