namespace StockVentas.Escritorio.Soporte;

/// <summary>
/// Usuario que inició sesión. Se recuerda su DNI y el objeto se pide siempre al comercio actual,
/// así sigue siendo correcto aunque el comercio se vuelva a leer del archivo.
/// </summary>
public sealed class Sesion
{
    private readonly Contenedor _contenedor;
    private int? _dni;

    public Sesion(Contenedor contenedor)
    {
        _contenedor = contenedor;
    }

    public Empleado? Usuario => _dni is { } dni ? _contenedor.Comercio.BuscarEmpleado(dni) : null;

    /// <summary>POLIMORFISMO: se le pregunta al propio objeto si es administrador.</summary>
    public bool EsAdministrador => Usuario?.EsAdministrador ?? false;

    /// <summary>
    /// Venta que se está armando (el carrito). Vive solo en memoria y se conserva al cambiar de pantalla.
    /// Por la regla de la Etapa 3, no se puede cerrar la propia caja con un carrito sin confirmar.
    /// </summary>
    public Venta? Carrito { get; set; }

    /// <summary>¿El usuario tiene su caja abierta? Si la tiene, no puede cerrar la sesión hasta cerrarla.</summary>
    public bool TieneCajaAbierta => Usuario is { } usuario && _contenedor.Comercio.CajaAbiertaDe(usuario.Dni) != null;

    public bool TieneCarritoConProductos => Carrito is { EstaConfirmada: false, Productos.Count: > 0 };

    public void Iniciar(Empleado usuario) => _dni = usuario.Dni;

    public void Cerrar()
    {
        _dni = null;
        Carrito = null;
    }
}
