using StockVentas.Infrastructure.Almacenamiento;
using StockVentas.Infrastructure.Respaldos;
using StockVentas.Infrastructure.Rutas;

namespace StockVentas.Tests.Apoyo;

/// <summary>Repositorio y copias reales sobre una carpeta temporal.</summary>
public sealed class EntornoDisco : IDisposable
{
    private readonly CarpetaTemporal _carpeta = new();

    public RutasApp Rutas { get; }
    public RelojFalso Reloj { get; } = new(new DateTime(2026, 11, 2, 9, 0, 0));
    public IHasherContrasenas Hasher { get; } = new HasherPbkdf2(1000);
    public RepositorioJson Repositorio { get; }
    public ServicioRespaldoZip Respaldos { get; }
    public Comercio Comercio { get; private set; }

    public EntornoDisco(int copiasAConservar = ReglasSistema.CopiasConservadas)
    {
        Rutas = new RutasApp(_carpeta.Ruta);
        Repositorio = new RepositorioJson(Rutas);
        Respaldos = new ServicioRespaldoZip(Rutas, Reloj, copiasAConservar);
        Comercio = Cargar();
    }

    /// <summary>Simula cerrar y volver a abrir el programa: se lee el archivo de nuevo.</summary>
    public Comercio Reiniciar() => Comercio = Cargar();

    private Comercio Cargar()
    {
        var comercio = Repositorio.Cargar();
        comercio.Conectar(Reloj, Hasher, Respaldos);
        return comercio;
    }

    public void Guardar() => Repositorio.Guardar(Comercio);

    public Administrador CrearAdministrador()
    {
        Comercio.CrearAdministrador("admin123");
        Guardar();
        return Comercio.Empleados.OfType<Administrador>().First();
    }

    public void Dispose() => _carpeta.Dispose();
}
