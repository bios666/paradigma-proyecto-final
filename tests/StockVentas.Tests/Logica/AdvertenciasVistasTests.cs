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
            CantidadInicial: 5, FechaVencimiento: e.Reloj.Ahora.AddDays(2), DiasAvisoVencimiento: 7, UmbralPocoStock: 2));
        Assert.Equal(1, e.Comercio.ContarAdvertenciasNuevas(e.Admin)); // por vencer

        e.Comercio.MarcarAdvertenciasVistas(e.Admin);
        Assert.Equal(0, e.Comercio.ContarAdvertenciasNuevas(e.Admin));

        e.Reloj.Avanzar(TimeSpan.FromDays(1));
        Assert.Equal(0, e.Comercio.ContarAdvertenciasNuevas(e.Admin)); // sigue «por vencer»: ya se vio

        e.Reloj.Avanzar(TimeSpan.FromDays(2));
        Assert.Equal(1, e.Comercio.ContarAdvertenciasNuevas(e.Admin)); // ahora está vencido: es un aviso nuevo
    }

    [Fact]
    public void Un_producto_que_llega_a_su_stock_minimo_es_un_aviso_y_quedarse_sin_stock_es_otro()
    {
        var e = new Entorno();
        var (empleado, _) = e.EmpleadoConCaja();
        var yerba = e.Comercio.AnadirProducto(e.Admin, new DatosProducto("Yerba", "Almacén", "Prov", 1000m, 50m,
            UmbralPocoStock: 3, CantidadInicial: 5));
        Assert.Equal(0, e.Comercio.ContarAdvertenciasNuevas(e.Admin)); // 5 > 3: todavía no avisa

        e.VenderEnEfectivo(empleado, yerba, 2);                         // quedan 3: llegó al stock mínimo
        Assert.True(yerba.TienePocoStock);
        Assert.Equal(1, e.Comercio.ContarAdvertenciasNuevas(e.Admin));

        e.Comercio.MarcarAdvertenciasVistas(e.Admin);
        e.VenderEnEfectivo(empleado, yerba, 1);                         // quedan 2: es el mismo aviso, ya visto
        Assert.Equal(0, e.Comercio.ContarAdvertenciasNuevas(e.Admin));

        e.VenderEnEfectivo(empleado, yerba, 2);                         // sin stock: es un aviso nuevo
        Assert.Equal(1, e.Comercio.ContarAdvertenciasNuevas(e.Admin));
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
