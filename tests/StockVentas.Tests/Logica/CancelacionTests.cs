namespace StockVentas.Tests.Logica;

public class CancelacionTests
{
    [Fact]
    public void Devolucion_repone_el_stock_y_resta_de_la_caja()
    {
        var e = new Entorno();
        var (empleado, caja) = e.EmpleadoConCaja(inicial: 0m);
        var producto = e.NuevoProducto(stock: 10);
        var venta = e.VenderEnEfectivo(empleado, producto, 3);

        e.Comercio.CancelarVenta(empleado, venta.NumeroVenta, MotivoCancelacion.Devolucion);

        Assert.Equal(10, producto.Cantidad);
        Assert.Equal(0m, caja.CalcularSaldo().VentasEfectivo);
        Assert.True(venta.EstaCancelada);
    }

    [Fact]
    public void Fallido_no_repone_stock_y_queda_en_la_lista_de_fallidos()
    {
        var e = new Entorno();
        var (empleado, caja) = e.EmpleadoConCaja(inicial: 0m);
        var producto = e.NuevoProducto(stock: 10);
        var venta = e.VenderEnEfectivo(empleado, producto, 2);

        e.Comercio.CancelarVenta(empleado, venta.NumeroVenta, MotivoCancelacion.Fallido, "No enciende");

        Assert.Equal(8, producto.Cantidad);
        Assert.Equal(0m, caja.CalcularSaldo().VentasEfectivo);
        var fallido = Assert.Single(e.Comercio.ListarFallidos(e.Admin));
        Assert.Equal(2, fallido.Cantidad);
    }

    [Fact]
    public void Vencido_no_repone_stock_y_resta_el_costo_de_las_ganancias()
    {
        var e = new Entorno();
        var (empleado, _) = e.EmpleadoConCaja();
        var producto = e.NuevoProducto(costo: 1000m, margen: 50m);
        e.VenderEnEfectivo(empleado, producto, 1);
        var vencida = e.VenderEnEfectivo(empleado, producto, 1);

        e.Comercio.CancelarVenta(empleado, vencida.NumeroVenta, MotivoCancelacion.Vencido);

        Assert.Equal(8, producto.Cantidad);
        var hoy = e.Reloj.Ahora.Date;
        var reporte = e.Comercio.CalcularGanancias(e.Admin, hoy, hoy.AddDays(1));
        Assert.Equal(1500m, reporte.Ventas);
        Assert.Equal(1000m, reporte.CostoVentas);
        Assert.Equal(1000m, reporte.CostoVencidos);
        Assert.Equal(-500m, reporte.Ganancia);
    }

    [Fact]
    public void Una_venta_no_se_cancela_dos_veces()
    {
        var e = new Entorno();
        var (empleado, _) = e.EmpleadoConCaja();
        var venta = e.VenderEnEfectivo(empleado, e.NuevoProducto(), 1);
        e.Comercio.CancelarVenta(empleado, venta.NumeroVenta, MotivoCancelacion.Devolucion);

        Assert.Throws<ReglaNegocioException>(() =>
            e.Comercio.CancelarVenta(empleado, venta.NumeroVenta, MotivoCancelacion.Devolucion));
    }

    [Fact]
    public void Otro_empleado_no_puede_cancelar_y_el_administrador_tampoco()
    {
        var e = new Entorno();
        var (juan, _) = e.EmpleadoConCaja(30111222, "juan");
        var (pedro, _) = e.EmpleadoConCaja(30111333, "pedro");
        var venta = e.VenderEnEfectivo(juan, e.NuevoProducto(), 1);

        Assert.Throws<ReglaNegocioException>(() =>
            e.Comercio.CancelarVenta(pedro, venta.NumeroVenta, MotivoCancelacion.Devolucion));
        Assert.Throws<ReglaNegocioException>(() =>
            e.Comercio.CancelarVenta(e.Admin, venta.NumeroVenta, MotivoCancelacion.Devolucion));
    }

    [Fact]
    public void Con_la_caja_cerrada_ya_no_se_puede_cancelar()
    {
        var e = new Entorno();
        var (empleado, _) = e.EmpleadoConCaja();
        var venta = e.VenderEnEfectivo(empleado, e.NuevoProducto(), 1);
        e.Comercio.CerrarCaja(empleado, 2500m);

        var ex = Assert.Throws<ReglaNegocioException>(() =>
            e.Comercio.CancelarVenta(empleado, venta.NumeroVenta, MotivoCancelacion.Devolucion));
        Assert.Contains("administrador", ex.Message);
    }

    [Fact]
    public void Cancelar_una_venta_a_cuenta_corriente_revierte_la_deuda()
    {
        var e = new Entorno();
        var (empleado, _) = e.EmpleadoConCaja();
        var cliente = e.NuevoCliente();
        var producto = e.NuevoProducto();
        var venta = e.VenderACuenta(empleado, producto, 2, cliente); // $3000
        e.Comercio.RegistrarPago(empleado, cliente.Dni, 1000m);

        var resultado = e.Comercio.CancelarVenta(empleado, venta.NumeroVenta, MotivoCancelacion.Devolucion);

        Assert.Equal(0m, cliente.Deuda);
        Assert.NotNull(resultado.Aviso); // ya había pagado una parte
        Assert.Equal(TipoMovimiento.AnulacionCompra, cliente.Movimientos[0].Tipo);
    }

    [Fact]
    public void Cancelar_hace_copia_de_seguridad_y_deja_registro_en_la_bitacora()
    {
        var e = new Entorno();
        var (empleado, _) = e.EmpleadoConCaja();
        var venta = e.VenderEnEfectivo(empleado, e.NuevoProducto(), 1);

        e.Comercio.CancelarVenta(empleado, venta.NumeroVenta, MotivoCancelacion.Devolucion);

        Assert.Contains($"antes-de-cancelar-venta-{venta.NumeroVenta}", e.Respaldo.Motivos);
        Assert.Contains(e.Comercio.ConsultarBitacora(e.Admin), b => b.Accion == "Venta cancelada");
    }
}
