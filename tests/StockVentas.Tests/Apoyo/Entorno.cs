namespace StockVentas.Tests.Apoyo;

/// <summary>Un Comercio en memoria, con un administrador ya creado, y atajos para armar escenarios.</summary>
public sealed class Entorno
{
    public const string ContrasenaAdmin = "admin123";

    public RelojFalso Reloj { get; } = new(new DateTime(2026, 11, 2, 9, 0, 0));
    public RespaldoFalso Respaldo { get; } = new();
    public IHasherContrasenas Hasher { get; } = new HasherPbkdf2(1000); // pocas iteraciones: solo para pruebas

    public Comercio Comercio { get; }
    public Administrador Admin { get; }
    public CredencialesGeneradas Credenciales { get; }

    public Entorno()
    {
        Comercio = new Comercio(Reloj, Hasher, Respaldo);
        Credenciales = Comercio.CrearAdministrador(ContrasenaAdmin);
        Admin = Comercio.Empleados.OfType<Administrador>().First();
    }

    public Empleado NuevoEmpleado(int dni = 30111222, string usuario = "juan") =>
        Comercio.AnadirEmpleado(Admin, new DatosEmpleado("Juan", "Pérez", dni, usuario, "clave123"));

    public Producto NuevoProducto(string descripcion = "Yerba 1 kg", decimal costo = 1000m, decimal margen = 50m, decimal stock = 10,
        UnidadMedida unidad = UnidadMedida.Unidad, string categoria = "Almacén") =>
        Comercio.AnadirProducto(Admin, new DatosProducto(descripcion, categoria, "Proveedor SA", costo, margen, CantidadInicial: stock,
            UnidadMedida: unidad));

    public Cliente NuevoCliente(int dni = 25111222) => Comercio.AnadirCliente(Admin, "María", "López", dni);

    /// <summary>Crea un empleado y le abre la caja.</summary>
    public (Empleado Empleado, Caja Caja) EmpleadoConCaja(int dni = 30111222, string usuario = "juan", decimal inicial = 1000m)
    {
        var empleado = NuevoEmpleado(dni, usuario);
        var caja = Comercio.AbrirCaja(empleado, inicial);
        return (empleado, caja);
    }

    public Venta VenderEnEfectivo(Empleado empleado, Producto producto, int cantidad)
    {
        var carrito = Comercio.NuevaVenta(empleado);
        carrito.AnadirProducto(producto, cantidad);
        var resumen = Comercio.CalcularResumen(carrito, MedioPago.Efectivo);
        return Comercio.ConfirmarVenta(empleado, carrito, MedioPago.Efectivo, null, resumen.Total);
    }

    public Venta VenderACuenta(Empleado empleado, Producto producto, int cantidad, Cliente cliente)
    {
        var carrito = Comercio.NuevaVenta(empleado);
        carrito.AnadirProducto(producto, cantidad);
        return Comercio.ConfirmarVenta(empleado, carrito, MedioPago.CuentaCorriente, cliente.Dni);
    }
}
