using StockVentas.Infrastructure.Rutas;

namespace StockVentas.Tests.Pantallas;

/// <summary>Cuadros de diálogo falsos: anotan lo que la pantalla le mostraría a la persona.</summary>
public sealed class DialogosFalsos : IDialogos
{
    public List<string> Informes { get; } = new();
    public List<string> Errores { get; } = new();
    public List<string> Tickets { get; } = new();
    public List<string> Preguntas { get; } = new();

    /// <summary>Qué responde la persona cuando se le pide confirmar.</summary>
    public bool Respuesta { get; set; } = true;

    public Task Informar(string titulo, string mensaje) { Informes.Add(mensaje); return Task.CompletedTask; }
    public Task Error(string titulo, string mensaje) { Errores.Add(mensaje); return Task.CompletedTask; }

    public Task<bool> Confirmar(string titulo, string mensaje, string textoSi = "Sí", string textoNo = "No", bool peligro = false)
    {
        Preguntas.Add(mensaje);
        return Task.FromResult(Respuesta);
    }

    public Task<string?> GuardarTexto(string nombreSugerido, string contenido) => Task.FromResult<string?>(null);

    public Task MostrarTicket(string texto, string nombreSugerido) { Tickets.Add(texto); return Task.CompletedTask; }
}

/// <summary>La aplicación sin ventanas: el contenedor real sobre archivos en una carpeta temporal.</summary>
public sealed class EntornoPantallas : IDisposable
{
    private readonly CarpetaTemporal _carpeta = new();

    public RutasApp Rutas { get; }
    public Contenedor Servicios { get; }
    public DialogosFalsos Dialogos { get; } = new();
    public Sesion Sesion { get; }
    public ContextoApp Contexto { get; }

    public EntornoPantallas()
    {
        Rutas = new RutasApp(_carpeta.Ruta);
        Servicios = new Contenedor(Rutas);
        Sesion = new Sesion(Servicios);
        Contexto = new ContextoApp(Servicios, Dialogos, Sesion);
        Credenciales = Servicios.Ejecutar(c => c.CrearAdministrador("admin123"));
    }

    /// <summary>Contraseña y claves de recuperación del administrador creado al empezar.</summary>
    public CredencialesGeneradas Credenciales { get; }

    public Administrador Admin => Servicios.Comercio.Empleados.OfType<Administrador>().Single();

    public Empleado CrearEmpleado(int dni = 30111222, string usuario = "juan") =>
        Servicios.Ejecutar(c => c.AnadirEmpleado(Admin, new DatosEmpleado("Juan", "Pérez", dni, usuario, "clave123")));

    public Producto CrearProducto(string descripcion = "Yerba 1 kg", decimal costo = 1000m, decimal margen = 50m,
        decimal stock = 10, string? codigoBarras = null, UnidadMedida unidad = UnidadMedida.Unidad, string categoria = "Almacén") =>
        Servicios.Ejecutar(c => c.AnadirProducto(Admin,
            new DatosProducto(descripcion, categoria, "Proveedor SA", costo, margen, codigoBarras, CantidadInicial: stock,
                UnidadMedida: unidad)));

    public void EntrarComo(Empleado usuario) => Sesion.Iniciar(usuario);

    /// <summary>Busca (o escanea) el producto, se abre su panel, se pone la cantidad y se acepta.</summary>
    public static async Task Agregar(NuevaVentaViewModel venta, string busqueda, string cantidad = "1")
    {
        venta.Busqueda = busqueda;
        await venta.AgregarPorEnterCommand.ExecuteAsync(null);
        venta.CantidadTexto = cantidad;
        venta.ConfirmarProductoCommand.Execute(null);
    }

    /// <summary>Productos → pestaña «Modificar Producto» (o «Dar de Baja»): busca arriba y elige el primero de la lista.</summary>
    public static async Task Elegir(ProductosViewModel productos, string busqueda, bool paraDarDeBaja = false)
    {
        if (paraDarDeBaja) productos.VerBajaCommand.Execute(null);
        else productos.VerModificarCommand.Execute(null);
        productos.Busqueda = busqueda;
        await productos.Sugerencias.First().ElegirCommand.ExecuteAsync(null);
    }

    /// <summary>El empleado entra y abre su caja desde la pantalla «Caja».</summary>
    public async Task AbrirCajaDe(Empleado empleado, string monto = "1000")
    {
        EntrarComo(empleado);
        var caja = new CajaViewModel(Contexto) { MontoInicialTexto = monto };
        await caja.AbrirCommand.ExecuteAsync(null);
    }

    public void Dispose() => _carpeta.Dispose();
}
