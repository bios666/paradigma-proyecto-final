using System.Reflection;

namespace StockVentas.Tests.Logica;

/// <summary>Pruebas que muestran los conceptos del Trabajo Práctico de Orientación a Objetos en el sistema.</summary>
public class ConceptosOOTests
{
    [Theory]
    [InlineData(typeof(Persona))]
    [InlineData(typeof(Empleado))]
    [InlineData(typeof(Administrador))]
    [InlineData(typeof(Cliente))]
    [InlineData(typeof(Producto))]
    [InlineData(typeof(Venta))]
    [InlineData(typeof(LineaVenta))]
    [InlineData(typeof(Caja))]
    [InlineData(typeof(MovimientoCuenta))]
    [InlineData(typeof(Comercio))]
    public void Encapsulamiento_ninguna_propiedad_se_puede_modificar_desde_afuera(Type tipo)
    {
        var conSetterPublico = tipo.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.SetMethod is { IsPublic: true })
            .Select(p => p.Name)
            .ToList();
        Assert.Empty(conSetterPublico);
    }

    [Fact]
    public void Clase_abstracta_Persona_no_se_puede_instanciar()
    {
        Assert.True(typeof(Persona).IsAbstract);
    }

    [Fact]
    public void Herencia_el_administrador_es_un_empleado_y_ambos_son_personas()
    {
        var e = new Entorno();
        var empleado = e.NuevoEmpleado();
        var cliente = e.NuevoCliente();

        Assert.IsAssignableFrom<Empleado>(e.Admin);
        Assert.IsAssignableFrom<Persona>(empleado);
        Assert.IsAssignableFrom<Persona>(cliente);
    }

    [Fact]
    public void Polimorfismo_cada_persona_responde_el_mismo_mensaje_a_su_manera()
    {
        var e = new Entorno();
        var personas = new List<Persona> { e.Admin, e.NuevoEmpleado(), e.NuevoCliente() };

        Assert.Equal(new[] { "Administrador", "Empleado", "Cliente" }, personas.Select(p => p.Rol));
        Assert.Contains("Deuda", personas[2].MostrarInfo());
        Assert.Contains("Usuario: juan", personas[1].MostrarInfo());
        Assert.True(e.Admin.EsAdministrador);
        Assert.False(((Empleado)personas[1]).EsAdministrador);
    }

    [Fact]
    public void Identidad_dos_objetos_con_el_mismo_dni_son_la_misma_persona()
    {
        var e = new Entorno();
        var cliente = e.NuevoCliente();
        var mismo = e.Comercio.BuscarCliente(cliente.Dni);
        var otro = e.NuevoCliente(26111222);

        Assert.True(cliente.Equals(mismo));
        Assert.True(cliente == mismo);
        Assert.True(cliente != otro);
        Assert.Equal(cliente.GetHashCode(), mismo!.GetHashCode());
    }

    [Fact]
    public void Interfaz_IBuscable_sirve_para_productos_y_personas()
    {
        var e = new Entorno();
        var buscables = new List<IBuscable> { e.NuevoProducto("Café molido"), e.NuevoCliente() };

        Assert.True(buscables[0].Coincide("cafe"));
        Assert.True(buscables[1].Coincide("lopez"));
        Assert.False(buscables[1].Coincide("café"));
    }

    [Fact]
    public void Interfaz_IMostrable_todos_saben_mostrar_su_informacion()
    {
        var e = new Entorno();
        var (empleado, caja) = e.EmpleadoConCaja();
        var venta = e.VenderEnEfectivo(empleado, e.NuevoProducto(), 1);
        var mostrables = new List<IMostrable> { e.Admin, caja, venta, e.Comercio.BuscarProducto(1)! };

        Assert.All(mostrables, m => Assert.False(string.IsNullOrWhiteSpace(m.MostrarInfo())));
    }

    [Fact]
    public void Sobrecarga_el_mismo_mensaje_con_distintos_parametros()
    {
        var e = new Entorno();
        var (empleado, _) = e.EmpleadoConCaja();
        var producto = e.Comercio.AnadirProducto(e.Admin,
            new DatosProducto("Yerba", "Almacén", "Prov", 100m, 10m, CodigoBarras: "779123", CantidadInicial: 5));

        Assert.Same(producto, e.Comercio.BuscarProducto(producto.Codigo)); // por código (long)
        Assert.Same(producto, e.Comercio.BuscarProducto("779123"));        // por código de barras (string)

        var carrito = e.Comercio.NuevaVenta(empleado);
        carrito.AnadirProducto(producto);     // una unidad
        carrito.AnadirProducto(producto, 2);  // dos más
        Assert.Equal(3, carrito.CantidadDe(producto.Codigo));
    }

    [Fact]
    public void Composicion_las_lineas_de_una_venta_solo_se_leen()
    {
        Assert.Contains("IReadOnly", typeof(Venta).GetProperty(nameof(Venta.Productos))!.PropertyType.Name);
        Assert.Contains("IReadOnly", typeof(Caja).GetProperty(nameof(Caja.Ventas))!.PropertyType.Name);
        Assert.Contains("IReadOnly", typeof(Cliente).GetProperty(nameof(Cliente.Movimientos))!.PropertyType.Name);
    }
}
