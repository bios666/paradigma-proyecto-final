namespace StockVentas.Tests.Logica;

public class EmpleadoTests
{
    [Fact]
    public void Solo_el_administrador_crea_empleados()
    {
        var e = new Entorno();
        var juan = e.NuevoEmpleado();
        Assert.Throws<ReglaNegocioException>(() =>
            e.Comercio.AnadirEmpleado(juan, new DatosEmpleado("Pedro", "Ruiz", 30111333, "pedro", "clave123")));
    }

    [Fact]
    public void Usuario_repetido_es_rechazado_sin_distinguir_mayusculas()
    {
        var e = new Entorno();
        e.NuevoEmpleado(30111222, "juan");
        Assert.Throws<ReglaNegocioException>(() => e.NuevoEmpleado(30111333, "JUAN"));
    }

    [Fact]
    public void Un_dni_no_puede_ser_empleado_y_cliente_a_la_vez()
    {
        var e = new Entorno();
        var cliente = e.NuevoCliente();
        Assert.Throws<ReglaNegocioException>(() => e.NuevoEmpleado(cliente.Dni, "otro"));
        var empleado = e.NuevoEmpleado();
        Assert.Throws<ReglaNegocioException>(() => e.NuevoCliente(empleado.Dni));
    }

    [Fact]
    public void El_administrador_no_se_puede_dar_de_baja()
    {
        var e = new Entorno();
        Assert.Throws<ReglaNegocioException>(() => e.Comercio.BorrarEmpleado(e.Admin, e.Admin.Dni));
    }

    [Fact]
    public void No_se_da_de_baja_a_un_empleado_con_caja_abierta()
    {
        var e = new Entorno();
        var (empleado, _) = e.EmpleadoConCaja();
        Assert.Throws<ReglaNegocioException>(() => e.Comercio.BorrarEmpleado(e.Admin, empleado.Dni));

        e.Comercio.CerrarCaja(empleado, 1000m);
        e.Comercio.BorrarEmpleado(e.Admin, empleado.Dni);
        Assert.False(empleado.Activo);
        Assert.DoesNotContain(empleado, e.Comercio.EmpleadosActivos);
    }

    [Fact]
    public void El_administrador_cambia_la_contrasena_de_un_empleado()
    {
        var e = new Entorno();
        var empleado = e.NuevoEmpleado();
        e.Comercio.CambiarContrasenaEmpleado(e.Admin, empleado.Dni, "nueva123");
        Assert.Same(empleado, e.Comercio.IniciarSesion("juan", "nueva123"));
    }

    [Fact]
    public void Contrasena_corta_es_rechazada()
    {
        var e = new Entorno();
        Assert.Throws<ReglaNegocioException>(() =>
            e.Comercio.AnadirEmpleado(e.Admin, new DatosEmpleado("Juan", "Pérez", 30111222, "juan", "123")));
    }

    [Fact]
    public void Horas_y_sueldo_los_carga_el_administrador()
    {
        var e = new Entorno();
        var empleado = e.NuevoEmpleado();
        Assert.Throws<ReglaNegocioException>(() => e.Comercio.CargarHorasYSueldo(empleado, empleado.Dni, 10m, 1000m));

        e.Comercio.CargarHorasYSueldo(e.Admin, empleado.Dni, 160m, 500000m);
        Assert.Equal(160m, empleado.HorasTrabajadas);
        Assert.Equal(500000m, empleado.Sueldo);
    }
}
