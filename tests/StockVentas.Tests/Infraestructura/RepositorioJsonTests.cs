using StockVentas.Infrastructure.Almacenamiento;

namespace StockVentas.Tests.Infraestructura;

public class RepositorioJsonTests
{
    private static Producto Producto(EntornoDisco d, Administrador admin, string descripcion = "Yerba") =>
        d.Comercio.AnadirProducto(admin, new DatosProducto(descripcion, "Almacén", "Prov", 100m, 10m, CantidadInicial: 5));

    [Fact]
    public void El_primer_uso_da_un_comercio_vacio_y_guardar_crea_el_archivo()
    {
        using var d = new EntornoDisco();
        Assert.True(d.Repositorio.EsPrimerUso);
        Assert.False(d.Comercio.ExisteAdministrador);

        d.Guardar();
        Assert.True(File.Exists(d.Repositorio.RutaArchivo));
        Assert.False(d.Repositorio.EsPrimerUso);
    }

    [Fact]
    public void Todo_el_comercio_persiste_despues_de_reiniciar()
    {
        using var d = new EntornoDisco();
        var admin = d.CrearAdministrador();
        var empleado = d.Comercio.AnadirEmpleado(admin, new DatosEmpleado("Juan", "Pérez", 30111222, "juan", "clave123"));
        var producto = Producto(d, admin);
        var cliente = d.Comercio.AnadirCliente(admin, "María", "López", 25111222);
        d.Comercio.CambiarRecargoTarjeta(admin, 10m);
        d.Comercio.AbrirCaja(empleado, 100m);
        var carrito = d.Comercio.NuevaVenta(empleado);
        carrito.AnadirProducto(producto, 2);
        d.Comercio.ConfirmarVenta(empleado, carrito, MedioPago.CuentaCorriente, cliente.Dni);
        d.Comercio.RegistrarPago(empleado, cliente.Dni, 50m);
        d.Guardar();

        var c = d.Reiniciar();

        Assert.Equal(10m, c.PorcentajeRecargoTarjeta);
        Assert.Equal(3, c.BuscarProducto(producto.Codigo)!.Cantidad);
        var venta = Assert.Single(c.Ventas);
        Assert.Equal(220m, venta.Total);
        Assert.Equal(2, venta.Productos[0].Cantidad);
        var clienteLeido = c.BuscarCliente(25111222)!;
        Assert.Equal(170m, clienteLeido.Deuda);
        Assert.Equal(2, clienteLeido.Movimientos.Count);
        Assert.Equal(50m, c.CajaAbiertaDe(empleado.Dni)!.CalcularSaldo().PagosDeuda);
        Assert.Same(c.BuscarEmpleado(30111222), c.IniciarSesion("juan", "clave123"));

        // Los contadores siguen desde donde quedaron.
        Assert.Equal(2, Producto(d, c.Empleados.OfType<Administrador>().Single(), "Fideos").Codigo);
    }

    [Fact]
    public void La_marca_del_producto_persiste_y_los_archivos_sin_marca_se_siguen_leyendo()
    {
        using var d = new EntornoDisco();
        var admin = d.CrearAdministrador();
        d.Comercio.AnadirProducto(admin, new DatosProducto("Yerba", "Almacén", "Prov", 100m, 10m, Marca: "Taragüí"));
        d.Guardar();
        Assert.Equal("Taragüí", d.Reiniciar().BuscarProducto(1L)!.Marca);

        // Un archivo hecho antes de que existiera la marca no la trae: se lee como «sin marca».
        var json = File.ReadAllText(d.Repositorio.RutaArchivo);
        var sinMarca = System.Text.RegularExpressions.Regex.Replace(json, "\"Marca\": \"[^\"]*\",\\s*", string.Empty);
        Assert.NotEqual(json, sinMarca); // se sacó la línea de la marca
        File.WriteAllText(d.Repositorio.RutaArchivo, sinMarca);
        Assert.Equal(string.Empty, d.Reiniciar().BuscarProducto(1L)!.Marca);
    }

    [Fact]
    public void El_administrador_se_lee_como_administrador_y_conserva_sus_codigos()
    {
        using var d = new EntornoDisco();
        d.CrearAdministrador();

        var admin = d.Reiniciar().Empleados.OfType<Administrador>().Single();
        Assert.Equal(2, admin.CodigosDisponibles);
        Assert.True(admin.VerificarContrasena("admin123", d.Hasher));
    }

    [Fact]
    public void Un_archivo_vacio_se_informa_y_no_se_pisa()
    {
        using var d = new EntornoDisco();
        File.WriteAllText(d.Repositorio.RutaArchivo, "   ");

        var ex = Assert.Throws<AlmacenamientoException>(() => d.Repositorio.Cargar());
        Assert.Contains("vacío", ex.Problemas[0]);
        Assert.Equal("   ", File.ReadAllText(d.Repositorio.RutaArchivo));
    }

    [Fact]
    public void Un_json_invalido_se_informa_y_no_se_pisa()
    {
        using var d = new EntornoDisco();
        File.WriteAllText(d.Repositorio.RutaArchivo, "{ esto no es json");

        var ex = Assert.Throws<AlmacenamientoException>(() => d.Repositorio.Cargar());
        Assert.Contains("dañado", ex.Problemas[0]);
        Assert.Equal("{ esto no es json", File.ReadAllText(d.Repositorio.RutaArchivo));
    }

    [Fact]
    public void Un_temporal_que_quedo_de_un_corte_se_descarta_y_el_original_sigue_valido()
    {
        using var d = new EntornoDisco();
        var admin = d.CrearAdministrador();
        Producto(d, admin);
        d.Guardar();
        File.WriteAllText(d.Repositorio.RutaArchivo + ".tmp", "{ a medio escribir");

        var c = d.Reiniciar();

        Assert.Single(c.BuscarProductos(null));
        Assert.False(File.Exists(d.Repositorio.RutaArchivo + ".tmp"));
    }

    [Fact]
    public void Despues_de_guardar_no_quedan_temporales()
    {
        using var d = new EntornoDisco();
        d.CrearAdministrador();
        Assert.Equal(new[] { RepositorioJson.NombreArchivo },
            Directory.GetFiles(d.Rutas.CarpetaDatos).Select(Path.GetFileName));
    }

    [Fact]
    public void Lo_que_se_calcula_no_se_guarda_en_el_archivo()
    {
        using var d = new EntornoDisco();
        var admin = d.CrearAdministrador();
        Producto(d, admin);
        d.Guardar();

        var json = File.ReadAllText(d.Repositorio.RutaArchivo);
        Assert.DoesNotContain("PrecioFinal", json);
        Assert.DoesNotContain("NombreCompleto", json);
        Assert.Contains("\"$type\": \"administrador\"", json);
    }
}
