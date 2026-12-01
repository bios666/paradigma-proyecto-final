namespace StockVentas.Tests.Logica;

public class HistorialTests
{
    [Fact]
    public void El_historial_filtra_por_estado_y_suma_solo_las_vigentes()
    {
        var e = new Entorno();
        var (empleado, _) = e.EmpleadoConCaja();
        var producto = e.NuevoProducto();
        e.VenderEnEfectivo(empleado, producto, 1);
        var cancelada = e.VenderEnEfectivo(empleado, producto, 1);
        e.Comercio.CancelarVenta(empleado, cancelada.NumeroVenta, MotivoCancelacion.Devolucion);

        var todas = e.Comercio.BuscarVentas(empleado, new FiltroVentas());
        Assert.Equal(2, todas.Ventas.Count);
        Assert.Equal(1500m, todas.TotalVigente);
        Assert.Single(e.Comercio.BuscarVentas(empleado, new FiltroVentas(Canceladas: true)).Ventas);
    }

    [Fact]
    public void La_bitacora_y_los_fallidos_son_solo_del_administrador()
    {
        var e = new Entorno();
        var empleado = e.NuevoEmpleado();
        Assert.Throws<ReglaNegocioException>(() => e.Comercio.ConsultarBitacora(empleado));
        Assert.Throws<ReglaNegocioException>(() => e.Comercio.ListarFallidos(empleado));
        Assert.Throws<ReglaNegocioException>(() =>
            e.Comercio.CalcularGanancias(empleado, DateTime.MinValue, DateTime.MaxValue));
    }

    [Fact]
    public void Un_empleado_puede_hacer_la_copia_de_su_turno_pero_no_listar_ni_restaurar()
    {
        var e = new Entorno();
        var empleado = e.NuevoEmpleado();

        Assert.Equal("turno-juan.zip", e.Comercio.CrearCopiaDeTurno(empleado));
        Assert.Throws<ReglaNegocioException>(() => e.Comercio.ListarCopias(empleado));
        Assert.Throws<ReglaNegocioException>(() => e.Comercio.AutorizarRestauracion(empleado));
        e.Comercio.AutorizarRestauracion(e.Admin);
    }
}
