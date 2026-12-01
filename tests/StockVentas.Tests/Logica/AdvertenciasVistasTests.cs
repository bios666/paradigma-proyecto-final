namespace StockVentas.Tests.Logica;

/// <summary>«Marcar como visto»: el número de advertencias nuevas vuelve a 0 hasta que pase algo nuevo.</summary>
public class AdvertenciasVistasTests
{
    private static void IntentoFallido(Entorno e) =>
        Assert.Throws<ReglaNegocioException>(() => e.Comercio.IniciarSesionAdministrador("contraseña mal escrita"));

    [Fact]
    public void Al_marcar_como_visto_el_numero_vuelve_a_cero_y_lo_nuevo_vuelve_a_contar()
    {
        var e = new Entorno();
        IntentoFallido(e);
        IntentoFallido(e);
        Assert.Equal(2, e.Comercio.ContarAdvertenciasNuevas(e.Admin));

        e.Reloj.Avanzar(TimeSpan.FromMinutes(1));
        e.Comercio.MarcarAdvertenciasVistas(e.Admin);
        Assert.Equal(0, e.Comercio.ContarAdvertenciasNuevas(e.Admin));
        Assert.Equal(2, e.Comercio.Advertencias(e.Admin).Count); // siguen en la lista, pero ya vistas

        e.Reloj.Avanzar(TimeSpan.FromMinutes(1));
        IntentoFallido(e);
        Assert.Equal(1, e.Comercio.ContarAdvertenciasNuevas(e.Admin));
    }

    [Fact]
    public void Un_producto_por_vencer_ya_visto_vuelve_a_ser_nuevo_cuando_vence()
    {
        var e = new Entorno();
        e.Comercio.AnadirProducto(e.Admin, new DatosProducto("Leche", "Lácteos", "La Serenísima", 1000m, 30m,
            CantidadInicial: 5, FechaVencimiento: e.Reloj.Ahora.AddDays(2), DiasAvisoVencimiento: 7));
        Assert.Equal(1, e.Comercio.ContarAdvertenciasNuevas(e.Admin)); // por vencer

        e.Comercio.MarcarAdvertenciasVistas(e.Admin);
        Assert.Equal(0, e.Comercio.ContarAdvertenciasNuevas(e.Admin));

        e.Reloj.Avanzar(TimeSpan.FromDays(1));
        Assert.Equal(0, e.Comercio.ContarAdvertenciasNuevas(e.Admin)); // sigue «por vencer»: ya se vio

        e.Reloj.Avanzar(TimeSpan.FromDays(2));
        Assert.Equal(1, e.Comercio.ContarAdvertenciasNuevas(e.Admin)); // ahora está vencido: es un aviso nuevo
    }

    [Fact]
    public void Solo_el_administrador_marca_sus_advertencias()
    {
        var e = new Entorno();
        var empleado = e.NuevoEmpleado();
        Assert.Throws<ReglaNegocioException>(() => e.Comercio.MarcarAdvertenciasVistas(empleado));
        Assert.Throws<ReglaNegocioException>(() => e.Comercio.ContarAdvertenciasNuevas(empleado));
    }
}
