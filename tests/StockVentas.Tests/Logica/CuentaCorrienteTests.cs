namespace StockVentas.Tests.Logica;

public class CuentaCorrienteTests
{
    [Fact]
    public void El_empleado_registra_un_pago_que_entra_como_efectivo_en_su_caja()
    {
        var e = new Entorno();
        var (empleado, caja) = e.EmpleadoConCaja(inicial: 0m);
        var cliente = e.NuevoCliente();
        e.VenderACuenta(empleado, e.NuevoProducto(), 1, cliente); // $1500

        e.Comercio.RegistrarPago(empleado, cliente.Dni, 500m);

        Assert.Equal(1000m, cliente.Deuda);
        Assert.Equal(500m, caja.CalcularSaldo().PagosDeuda);
        Assert.Equal(500m, caja.CalcularSaldo().SaldoEfectivo);
        Assert.Single(caja.Cobros);
    }

    [Fact]
    public void Para_cobrar_un_pago_hace_falta_caja_abierta()
    {
        var e = new Entorno();
        var empleado = e.NuevoEmpleado();
        var cliente = e.NuevoCliente();
        e.Comercio.RegistrarCompraManual(e.Admin, cliente.Dni, 100m, "Fiado");

        Assert.Throws<ReglaNegocioException>(() => e.Comercio.RegistrarPago(empleado, cliente.Dni, 50m));
    }

    [Fact]
    public void El_pago_no_puede_superar_la_deuda()
    {
        var e = new Entorno();
        var (empleado, _) = e.EmpleadoConCaja();
        var cliente = e.NuevoCliente();
        e.Comercio.RegistrarCompraManual(e.Admin, cliente.Dni, 100m, "Fiado");

        Assert.Throws<ReglaNegocioException>(() => e.Comercio.RegistrarPago(empleado, cliente.Dni, 150m));
        Assert.Equal(100m, cliente.Deuda);
    }

    [Fact]
    public void El_administrador_registra_una_entrega_de_dinero_que_no_entra_en_ninguna_caja()
    {
        var e = new Entorno();
        var cliente = e.NuevoCliente();
        e.Comercio.RegistrarCompraManual(e.Admin, cliente.Dni, 100m, "Fiado");

        var entrega = e.Comercio.RegistrarPago(e.Admin, cliente.Dni, 40m);

        Assert.Equal(60m, cliente.Deuda);
        Assert.Equal(TipoMovimiento.Pago, entrega.Tipo);
        Assert.Null(entrega.NumeroCaja);
        Assert.Empty(e.Comercio.Cajas);
        Assert.Throws<ReglaNegocioException>(() => e.Comercio.RegistrarPago(e.Admin, cliente.Dni, 100m)); // más que la deuda
    }

    [Fact]
    public void Solo_el_administrador_da_de_alta_clientes()
    {
        var e = new Entorno();
        var empleado = e.NuevoEmpleado();
        var ex = Assert.Throws<ReglaNegocioException>(() => e.Comercio.AnadirCliente(empleado, "Ana", "López", 25111222));
        Assert.Contains("administrador", ex.Message);
        Assert.Empty(e.Comercio.BuscarClientes(null));

        e.Comercio.AnadirCliente(e.Admin, "Ana", "López", 25111222);
        Assert.Single(e.Comercio.BuscarClientes(null));
    }

    [Fact]
    public void El_empleado_puede_consultar_pero_no_cargar_compras()
    {
        var e = new Entorno();
        var empleado = e.NuevoEmpleado();
        var cliente = e.NuevoCliente();

        Assert.Same(cliente, e.Comercio.ConsultarCuenta(empleado, cliente.Dni));
        Assert.Throws<ReglaNegocioException>(() =>
            e.Comercio.RegistrarCompraManual(empleado, cliente.Dni, 100m, "Fiado"));
    }

    [Fact]
    public void El_administrador_modifica_y_anula_compras_cargadas_a_mano()
    {
        var e = new Entorno();
        var cliente = e.NuevoCliente();
        var compra = e.Comercio.RegistrarCompraManual(e.Admin, cliente.Dni, 100m, "Fiado");

        e.Comercio.ModificarCompraManual(e.Admin, compra.Id, 150m, "Fiado corregido");
        Assert.Equal(150m, cliente.Deuda);

        e.Comercio.ModificarCompraManual(e.Admin, compra.Id, 80m, "Fiado corregido");
        Assert.Equal(80m, cliente.Deuda);

        e.Comercio.AnularCompraManual(e.Admin, compra.Id, "Cargada por error");
        Assert.Equal(0m, cliente.Deuda);
        Assert.True(compra.Anulado);
    }

    [Fact]
    public void No_se_anula_una_compra_si_el_cliente_ya_pago_una_parte()
    {
        var e = new Entorno();
        var (empleado, _) = e.EmpleadoConCaja();
        var cliente = e.NuevoCliente();
        var compra = e.Comercio.RegistrarCompraManual(e.Admin, cliente.Dni, 100m, "Fiado");
        e.Comercio.RegistrarPago(empleado, cliente.Dni, 30m);

        Assert.Throws<ReglaNegocioException>(() => e.Comercio.AnularCompraManual(e.Admin, compra.Id, "error"));
        Assert.Equal(70m, cliente.Deuda);
    }

    [Fact]
    public void Las_compras_de_ventas_no_se_corrigen_desde_aca()
    {
        var e = new Entorno();
        var (empleado, _) = e.EmpleadoConCaja();
        var cliente = e.NuevoCliente();
        e.VenderACuenta(empleado, e.NuevoProducto(), 1, cliente);
        var movimiento = cliente.Movimientos[0];

        var ex = Assert.Throws<ReglaNegocioException>(() =>
            e.Comercio.AnularCompraManual(e.Admin, movimiento.Id, "error"));
        Assert.Contains("cancelando la venta", ex.Message);
    }

    [Fact]
    public void Un_cliente_con_deuda_no_se_puede_dar_de_baja()
    {
        var e = new Entorno();
        var cliente = e.NuevoCliente();
        e.Comercio.RegistrarCompraManual(e.Admin, cliente.Dni, 100m, "Fiado");

        Assert.Throws<ReglaNegocioException>(() => e.Comercio.BorrarCliente(e.Admin, cliente.Dni));
        Assert.True(cliente.Activo);
    }

    [Fact]
    public void La_deuda_nunca_queda_negativa()
    {
        var e = new Entorno();
        var (empleado, _) = e.EmpleadoConCaja();
        var cliente = e.NuevoCliente();
        Assert.Throws<ReglaNegocioException>(() => e.Comercio.RegistrarPago(empleado, cliente.Dni, 1m));
        Assert.Equal(0m, cliente.Deuda);
    }
}
