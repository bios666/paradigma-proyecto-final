namespace StockVentas.Tests.Logica;

public class VentaTests
{
    [Fact]
    public void Una_venta_descuenta_el_stock_y_numera_correlativamente()
    {
        var e = new Entorno();
        var (empleado, caja) = e.EmpleadoConCaja();
        var producto = e.NuevoProducto(stock: 10);

        var v1 = e.VenderEnEfectivo(empleado, producto, 3);
        var v2 = e.VenderEnEfectivo(empleado, producto, 2);

        Assert.Equal(5, producto.Cantidad);
        Assert.Equal(1, v1.NumeroVenta);
        Assert.Equal(2, v2.NumeroVenta);
        Assert.Equal(2, caja.Ventas.Count);
    }

    [Fact]
    public void No_se_puede_vender_mas_que_el_stock_y_el_mensaje_dice_cuanto_queda()
    {
        var e = new Entorno();
        var (empleado, _) = e.EmpleadoConCaja();
        var producto = e.NuevoProducto(stock: 2);
        var carrito = e.Comercio.NuevaVenta(empleado);

        var ex = Assert.Throws<ReglaNegocioException>(() => carrito.AnadirProducto(producto, 3));
        Assert.Contains("Quedan 2", ex.Message);
    }

    [Fact]
    public void Sumar_al_carrito_respeta_lo_que_ya_se_agrego()
    {
        var e = new Entorno();
        var (empleado, _) = e.EmpleadoConCaja();
        var producto = e.NuevoProducto(stock: 3);
        var carrito = e.Comercio.NuevaVenta(empleado);

        carrito.AnadirProducto(producto, 2);
        carrito.AnadirProducto(producto, 1);
        Assert.Single(carrito.Productos);
        Assert.Equal(3, carrito.Productos[0].Cantidad);
        Assert.Throws<ReglaNegocioException>(() => carrito.AnadirCantidad(producto, 1));

        carrito.EliminarProducto(producto.Codigo);
        Assert.Empty(carrito.Productos);
    }

    [Fact]
    public void Sin_caja_abierta_no_se_puede_vender()
    {
        var e = new Entorno();
        var empleado = e.NuevoEmpleado();
        var ex = Assert.Throws<ReglaNegocioException>(() => e.Comercio.NuevaVenta(empleado));
        Assert.Contains("abrir tu caja", ex.Message);
    }

    [Fact]
    public void El_administrador_no_vende()
    {
        var e = new Entorno();
        var ex = Assert.Throws<ReglaNegocioException>(() => e.Comercio.NuevaVenta(e.Admin));
        Assert.Contains("El administrador no vende", ex.Message);

        // Tampoco puede confirmar ni cancelar la venta de un empleado.
        var (empleado, _) = e.EmpleadoConCaja();
        var carrito = e.Comercio.NuevaVenta(empleado);
        carrito.AnadirProducto(e.NuevoProducto(), 1);
        Assert.Throws<ReglaNegocioException>(() => e.Comercio.ConfirmarVenta(e.Admin, carrito, MedioPago.Transferencia));
        var venta = e.Comercio.ConfirmarVenta(empleado, carrito, MedioPago.Transferencia);
        Assert.Throws<ReglaNegocioException>(() =>
            e.Comercio.CancelarVenta(e.Admin, venta.NumeroVenta, MotivoCancelacion.Devolucion));
        Assert.False(venta.EstaCancelada);
    }

    [Fact]
    public void Venta_vacia_es_rechazada()
    {
        var e = new Entorno();
        var (empleado, _) = e.EmpleadoConCaja();
        var carrito = e.Comercio.NuevaVenta(empleado);
        Assert.Throws<ReglaNegocioException>(() =>
            e.Comercio.ConfirmarVenta(empleado, carrito, MedioPago.Transferencia));
    }

    [Fact]
    public void Efectivo_calcula_el_vuelto_y_exige_monto_suficiente()
    {
        var e = new Entorno();
        var (empleado, _) = e.EmpleadoConCaja();
        var producto = e.NuevoProducto(costo: 1000m, margen: 50m); // $1500
        var carrito = e.Comercio.NuevaVenta(empleado);
        carrito.AnadirProducto(producto, 1);

        Assert.Throws<ReglaNegocioException>(() =>
            e.Comercio.ConfirmarVenta(empleado, carrito, MedioPago.Efectivo, null, 1000m));
        Assert.Equal(10, producto.Cantidad); // el intento fallido no tocó nada
        Assert.False(carrito.EstaConfirmada);

        var venta = e.Comercio.ConfirmarVenta(empleado, carrito, MedioPago.Efectivo, null, 2000m);
        Assert.Equal(500m, venta.Vuelto);
    }

    [Fact]
    public void Tarjeta_informa_y_suma_el_recargo()
    {
        var e = new Entorno();
        e.Comercio.CambiarRecargoTarjeta(e.Admin, 10m);
        var (empleado, caja) = e.EmpleadoConCaja();
        var producto = e.NuevoProducto(costo: 1000m, margen: 50m);
        var carrito = e.Comercio.NuevaVenta(empleado);
        carrito.AnadirProducto(producto, 2); // $3000

        var resumen = e.Comercio.CalcularResumen(carrito, MedioPago.Tarjeta);
        Assert.Equal(300m, resumen.Recargo);
        Assert.Equal(3300m, resumen.Total);
        Assert.Equal(0m, e.Comercio.CalcularResumen(carrito, MedioPago.Efectivo).Recargo);

        var venta = e.Comercio.ConfirmarVenta(empleado, carrito, MedioPago.Tarjeta);
        Assert.Equal(3300m, venta.Total);
        Assert.Equal(3300m, caja.CalcularSaldo().VentasTarjeta);
    }

    [Fact]
    public void Cuenta_corriente_exige_cliente_y_suma_deuda()
    {
        var e = new Entorno();
        var (empleado, _) = e.EmpleadoConCaja();
        var producto = e.NuevoProducto();
        var cliente = e.NuevoCliente();
        var carrito = e.Comercio.NuevaVenta(empleado);
        carrito.AnadirProducto(producto, 1);

        Assert.Throws<ReglaNegocioException>(() =>
            e.Comercio.ConfirmarVenta(empleado, carrito, MedioPago.CuentaCorriente));

        e.Comercio.ConfirmarVenta(empleado, carrito, MedioPago.CuentaCorriente, cliente.Dni);
        Assert.Equal(1500m, cliente.Deuda);
        Assert.Single(cliente.Movimientos);
        Assert.Equal(TipoMovimiento.CompraVenta, cliente.Movimientos[0].Tipo);
    }

    [Fact]
    public void Un_carrito_confirmado_no_se_puede_confirmar_dos_veces_ni_modificar()
    {
        var e = new Entorno();
        var (empleado, _) = e.EmpleadoConCaja();
        var producto = e.NuevoProducto();
        var venta = e.VenderEnEfectivo(empleado, producto, 1);

        Assert.Throws<ReglaNegocioException>(() =>
            e.Comercio.ConfirmarVenta(empleado, venta, MedioPago.Efectivo, null, 5000m));
        Assert.Throws<ReglaNegocioException>(() => venta.AnadirProducto(producto, 1));
        Assert.Equal(9, producto.Cantidad);
    }

    [Fact]
    public void Cambiar_el_precio_no_modifica_ventas_anteriores()
    {
        var e = new Entorno();
        var (empleado, _) = e.EmpleadoConCaja();
        var producto = e.NuevoProducto(costo: 1000m, margen: 50m);
        var venta = e.VenderEnEfectivo(empleado, producto, 1);

        e.Comercio.ModificarProducto(e.Admin, producto.Codigo,
            new DatosProducto(producto.Descripcion, "Almacén", "Proveedor SA", 2000m, 50m));

        Assert.Equal(3000m, producto.PrecioFinal);
        Assert.Equal(1500m, venta.Total);
    }

    [Fact]
    public void El_ticket_incluye_total_y_vuelto_pero_no_quien_atendio_ni_el_cliente()
    {
        var e = new Entorno();
        var (empleado, _) = e.EmpleadoConCaja();
        var producto = e.NuevoProducto();
        var carrito = e.Comercio.NuevaVenta(empleado);
        carrito.AnadirProducto(producto, 1);
        var venta = e.Comercio.ConfirmarVenta(empleado, carrito, MedioPago.Efectivo, null, 2000m);

        var ticket = e.Comercio.TicketVenta(venta.NumeroVenta);
        Assert.DoesNotContain("Juan Pérez", ticket);
        Assert.DoesNotContain("Atendió", ticket);
        Assert.DoesNotContain("Cliente", ticket);
        Assert.Contains("TOTAL", ticket);
        Assert.Contains("1.500,00", ticket);
        Assert.Contains("Vuelto", ticket);
        Assert.Contains("500,00", ticket);
    }
}
