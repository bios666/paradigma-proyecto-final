namespace StockVentas.Core.Modelos;

/// <summary>
/// AGREGACIÓN: empleados, clientes y productos. Son personas y cosas que existen por sí mismas;
/// el comercio las conoce y las agrupa en listas.
/// COMPOSICIÓN: las cajas (con sus ventas adentro) y la bitácora. Las crea el propio comercio y no
/// existen fuera de él.
/// </summary>
public partial class Comercio
{
    [JsonInclude, JsonPropertyName("Empleados")] private List<Empleado> _empleados = new();
    [JsonInclude, JsonPropertyName("Clientes")] private List<Cliente> _clientes = new();
    [JsonInclude, JsonPropertyName("Productos")] private List<Producto> _productos = new();
    [JsonInclude, JsonPropertyName("Cajas")] private List<Caja> _cajas = new();
    [JsonInclude, JsonPropertyName("Bitacora")] private List<EntradaBitacora> _bitacora = new();

    [JsonInclude] public decimal PorcentajeRecargoTarjeta { get; private set; }

    [JsonInclude] public decimal PorcentajeRecargoQR { get; private set; }

    public static bool TieneRecargo(MedioPago medio) => medio is MedioPago.Tarjeta or MedioPago.QR;

    public decimal PorcentajeRecargo(MedioPago medio) => medio switch
    {
        MedioPago.Tarjeta => PorcentajeRecargoTarjeta,
        MedioPago.QR => PorcentajeRecargoQR,
        _ => 0m
    };

    [JsonInclude, JsonPropertyName("UltimoNumeroVenta")] private int _ultimoNumeroVenta;
    [JsonInclude, JsonPropertyName("UltimoNumeroCaja")] private int _ultimoNumeroCaja;
    [JsonInclude, JsonPropertyName("UltimoCodigoProducto")] private long _ultimoCodigoProducto;
    [JsonInclude, JsonPropertyName("UltimoIdMovimiento")] private int _ultimoIdMovimiento;

    // ASOCIACIÓN: el comercio «usa un» reloj, un hasher de contraseñas y un servicio de copias de seguridad.
    private IReloj _reloj;
    private IHasherContrasenas _hasher;
    private IServicioRespaldo? _respaldo;

    [JsonConstructor]
    private Comercio() : this(null) { }

    public Comercio(IReloj? reloj = null, IHasherContrasenas? hasher = null, IServicioRespaldo? respaldo = null)
    {
        _reloj = reloj ?? new RelojSistema();
        _hasher = hasher ?? new HasherPbkdf2();
        _respaldo = respaldo;
    }

    public void Conectar(IReloj reloj, IHasherContrasenas hasher, IServicioRespaldo? respaldo)
    {
        _reloj = reloj;
        _hasher = hasher;
        _respaldo = respaldo;
    }

    public DateTime Ahora => _reloj.Ahora;

    // POLIMORFISMO: los permisos le preguntan EsAdministrador y PuedeVender a cualquier Empleado;
    // el Administrador responde distinto porque los redefine.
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

    private static Empleado ExigirVendedor(Empleado? usuario)
    {
        var empleado = ExigirSesion(usuario);
        if (!empleado.PuedeVender)
            throw new ReglaNegocioException("El administrador no vende ni tiene caja: las ventas y las cajas son de los empleados.");
        return empleado;
    }

    private void Registrar(Empleado? usuario, string accion, string detalle) =>
        _bitacora.Add(new EntradaBitacora(_reloj.Ahora, usuario, accion, detalle));

    private void HacerCopia(string motivo) => _respaldo?.CrearRespaldo(motivo);

    private int SiguienteIdMovimiento() => ++_ultimoIdMovimiento;

    private bool DniEnUso(int dni) => _empleados.Any(e => e.Dni == dni) || _clientes.Any(c => c.Dni == dni);

    // POLIMORFISMO: sirve para productos, clientes o empleados, porque todos implementan IBuscable
    // y responden el mismo mensaje Coincide(texto).
    private static IEnumerable<T> Filtrar<T>(IEnumerable<T> elementos, string? texto) where T : IBuscable =>
        string.IsNullOrWhiteSpace(texto) ? elementos : elementos.Where(e => e.Coincide(texto));
}
