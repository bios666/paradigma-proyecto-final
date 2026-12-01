using StockVentas.Infrastructure.Almacenamiento;
using StockVentas.Infrastructure.Respaldos;
using StockVentas.Infrastructure.Rutas;

namespace StockVentas.Escritorio.Soporte;

/// <summary>
/// Arma los objetos una sola vez al iniciar: lee el <see cref="Comercio"/> del archivo y le indica
/// con qué reloj, hasher y servicio de copias trabaja. Después de cada operación que cambia datos,
/// la pantalla llama a <see cref="Ejecutar{T}"/>, que además guarda el archivo.
/// </summary>
public sealed class Contenedor
{
    public RutasApp Rutas { get; }
    public IReloj Reloj { get; } = new RelojSistema();
    public IHasherContrasenas Hasher { get; } = new HasherPbkdf2();
    public RepositorioJson Repositorio { get; }
    public ServicioRespaldoZip Respaldos { get; }

    /// <summary>El comercio en memoria. Cambia de objeto si hay que volver a leer el archivo.</summary>
    public Comercio Comercio { get; private set; }

    /// <summary>True si al abrir el programa todavía no existía el archivo de datos.</summary>
    public bool EraPrimerUso { get; }

    /// <summary>Lanza <see cref="AlmacenamientoException"/> si el archivo de datos está dañado.</summary>
    public Contenedor(RutasApp rutas)
    {
        Rutas = rutas;
        Repositorio = new RepositorioJson(rutas);
        Respaldos = new ServicioRespaldoZip(rutas, Reloj);
        EraPrimerUso = Repositorio.EsPrimerUso;
        Comercio = Cargar();
    }

    /// <summary>Envía un mensaje al comercio y guarda el resultado en el archivo.</summary>
    public T Ejecutar<T>(Func<Comercio, T> accion)
    {
        var resultado = accion(Comercio);
        Guardar();
        return resultado;
    }

    public void Ejecutar(Action<Comercio> accion) => Ejecutar(c => { accion(c); return true; });

    /// <summary>
    /// Guarda el comercio. Si falla, se descartan los cambios en memoria volviendo a leer el archivo,
    /// y se avisa el error original.
    /// </summary>
    public void Guardar()
    {
        try
        {
            Repositorio.Guardar(Comercio);
        }
        catch (AlmacenamientoException)
        {
            try { Recargar(); } catch (AlmacenamientoException) { /* se informa el error original */ }
            throw;
        }
    }

    /// <summary>
    /// Guarda lo que quedó anotado aunque la operación haya fallado (por ejemplo, el aviso de intentos
    /// excedidos). Si no se puede guardar, solo se registra en errores.log.
    /// </summary>
    public void GuardarSinAvisar()
    {
        try { Guardar(); }
        catch (AlmacenamientoException ex) { Registro.Error(ex); }
    }

    public void Recargar() => Comercio = Cargar();

    /// <summary>
    /// Restaura una copia de seguridad (solo el administrador). Reemplaza el archivo de datos, vuelve a leerlo
    /// y deja constancia en la bitácora del comercio restaurado. Antes de reemplazar, el servicio de copias
    /// guarda una copia del estado actual («antes-de-restaurar»), así que también se puede volver atrás.
    /// </summary>
    public void RestaurarCopia(Empleado? usuario, string nombreCopia)
    {
        Comercio.AutorizarRestauracion(usuario);
        Respaldos.Restaurar(nombreCopia);
        Recargar();
        var admin = Comercio.BuscarEmpleado(usuario!.Dni);
        Ejecutar(c => c.RegistrarRestauracion(admin, nombreCopia));
    }

    private Comercio Cargar()
    {
        var comercio = Repositorio.Cargar();
        comercio.Conectar(Reloj, Hasher, Respaldos);

        // Datos de versiones anteriores (una caja abierta del administrador, categorías escritas a mano): se arreglan
        // y se guardan. Si no se puede guardar ahora, queda arreglado en memoria y se guarda con la próxima operación.
        if (comercio.ActualizarDatosAnteriores() > 0)
        {
            try { Repositorio.Guardar(comercio); }
            catch (AlmacenamientoException ex) { Registro.Error(ex); }
        }
        return comercio;
    }
}
