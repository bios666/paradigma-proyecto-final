namespace StockVentas.Core.Modelos;

/// <summary>
/// El comercio completo, como la clase «Banco» del apunte: es el objeto que coordina a los demás.
/// Recibe cada pedido de la pantalla, revisa los permisos y le envía MENSAJES a los objetos que
/// corresponden (por ejemplo: caja.RegistrarVenta(venta), producto.DescontarStock(n), cliente.Pagar(...)).
///
/// RELACIONES:
/// - AGREGACIÓN: empleados, clientes y productos. Son personas y cosas que existen por sí mismas;
///   el comercio las conoce y las agrupa en listas.
/// - COMPOSICIÓN: las cajas (con sus ventas adentro) y la bitácora. Las crea el propio comercio y no
///   existen fuera de él.
///
/// Está dividida en varios archivos (partial) por tema: Comercio.Personas, Comercio.Productos,
/// Comercio.CajasYVentas y Comercio.Consultas.
/// </summary>
public partial class Comercio
{
    // ---- Estado (todo privado; afuera solo se puede leer) ----

    [JsonInclude, JsonPropertyName("Empleados")] private List<Empleado> _empleados = new();
    [JsonInclude, JsonPropertyName("Clientes")] private List<Cliente> _clientes = new();
    [JsonInclude, JsonPropertyName("Productos")] private List<Producto> _productos = new();
    [JsonInclude, JsonPropertyName("Cajas")] private List<Caja> _cajas = new();
    [JsonInclude, JsonPropertyName("Bitacora")] private List<EntradaBitacora> _bitacora = new();

    /// <summary>Recargo por pago con tarjeta de crédito, en porcentaje. 0 = sin recargo.</summary>
    [JsonInclude] public decimal PorcentajeRecargoTarjeta { get; private set; }

    /// <summary>Recargo por pago con QR, en porcentaje. 0 = sin recargo.</summary>
    [JsonInclude] public decimal PorcentajeRecargoQR { get; private set; }

    /// <summary>Medios de pago que pueden tener recargo (los demás nunca tienen).</summary>
    public static bool TieneRecargo(MedioPago medio) => medio is MedioPago.Tarjeta or MedioPago.QR;

    /// <summary>Recargo vigente para ese medio de pago (débito, transferencia, efectivo y cuenta corriente: 0).</summary>
    public decimal PorcentajeRecargo(MedioPago medio) => medio switch
    {
        MedioPago.Tarjeta => PorcentajeRecargoTarjeta,
        MedioPago.QR => PorcentajeRecargoQR,
        _ => 0m
    };

    // Contadores correlativos
    [JsonInclude, JsonPropertyName("UltimoNumeroVenta")] private int _ultimoNumeroVenta;
    [JsonInclude, JsonPropertyName("UltimoNumeroCaja")] private int _ultimoNumeroCaja;
    [JsonInclude, JsonPropertyName("UltimoCodigoProducto")] private long _ultimoCodigoProducto;
    [JsonInclude, JsonPropertyName("UltimoIdMovimiento")] private int _ultimoIdMovimiento;

    // ---- Colaboradores (ASOCIACIÓN: el comercio «usa un» reloj, un hasher y un servicio de copias) ----
    // No se guardan en el archivo.

    private IReloj _reloj;
    private IHasherContrasenas _hasher;
    private IServicioRespaldo? _respaldo;

    [JsonConstructor]
    private Comercio() : this(null) { }

    /// <summary>Crea un comercio vacío (primer uso del sistema).</summary>
    public Comercio(IReloj? reloj = null, IHasherContrasenas? hasher = null, IServicioRespaldo? respaldo = null)
    {
        _reloj = reloj ?? new RelojSistema();
        _hasher = hasher ?? new HasherPbkdf2();
        _respaldo = respaldo;
    }

    /// <summary>Después de leer el comercio del archivo, se le indican los colaboradores que va a usar.</summary>
    public void Conectar(IReloj reloj, IHasherContrasenas hasher, IServicioRespaldo? respaldo)
    {
        _reloj = reloj;
        _hasher = hasher;
        _respaldo = respaldo;
    }

    public DateTime Ahora => _reloj.Ahora;

    // ---- Permisos: usan POLIMORFISMO (cada tipo de empleado responde distinto) ----

    private static Empleado ExigirSesion(Empleado? usuario)
    {
        if (usuario is null)
            throw new ReglaNegocioException("Tenés que iniciar sesión para hacer esto.");
        if (!usuario.Activo)
            throw new ReglaNegocioException("Este usuario está dado de baja.");
        return usuario;
    }

    private static Administrador ExigirAdministrador(Empleado? usuario)
    {
        var activo = ExigirSesion(usuario);
        if (!activo.EsAdministrador || activo is not Administrador administrador)
            throw new ReglaNegocioException("Esta operación solo la puede realizar el administrador.");
        return administrador;
    }

    /// <summary>Vender, cobrar y manejar una caja es cosa de los empleados: el administrador responde que no.</summary>
    private static Empleado ExigirVendedor(Empleado? usuario)
    {
        var empleado = ExigirSesion(usuario);
        if (!empleado.PuedeVender)
            throw new ReglaNegocioException("El administrador no vende ni tiene caja: las ventas y las cajas son de los empleados.");
        return empleado;
    }

    // ---- Ayudas internas ----

    private void Registrar(Empleado? usuario, string accion, string detalle) =>
        _bitacora.Add(new EntradaBitacora(_reloj.Ahora, usuario, accion, detalle));

    private void HacerCopia(string motivo) => _respaldo?.CrearRespaldo(motivo);

    private int SiguienteIdMovimiento() => ++_ultimoIdMovimiento;

    /// <summary>Un mismo DNI no puede ser empleado y cliente a la vez, ni repetirse.</summary>
    private bool DniEnUso(int dni) => _empleados.Any(e => e.Dni == dni) || _clientes.Any(c => c.Dni == dni);

    /// <summary>
    /// Búsqueda común gracias a la INTERFAZ IBuscable: sirve para productos, clientes o empleados,
    /// porque a todos se les puede enviar el mismo mensaje «Coincide(texto)».
    /// </summary>
    private static IEnumerable<T> Filtrar<T>(IEnumerable<T> elementos, string? texto) where T : IBuscable =>
        string.IsNullOrWhiteSpace(texto) ? elementos : elementos.Where(e => e.Coincide(texto));
}
