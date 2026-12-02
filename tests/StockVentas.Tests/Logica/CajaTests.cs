namespace StockVentas.Tests.Logica;

public class CajaTests
{
    [Fact]
    public void Un_empleado_no_puede_tener_dos_cajas_abiertas()
    {
        var e = new Entorno();
        var (empleado, _) = e.EmpleadoConCaja();
        Assert.Throws<ReglaNegocioException>(() => e.Comercio.AbrirCaja(empleado, 0m));
    }

    [Fact]
    public void Varios_empleados_pueden_tener_su_caja_abierta_a_la_vez()
    {
        var e = new Entorno();
        e.EmpleadoConCaja(30111222, "juan");
        e.EmpleadoConCaja(30111333, "pedro");
        Assert.Equal(2, e.Comercio.CajasAbiertas.Count);
    }

    [Fact]
    public void El_administrador_no_tiene_caja_ni_vende()
    {
        var e = new Entorno();
        Assert.False(e.Admin.PuedeVender);                    // POLIMORFISMO: el administrador responde que no
        Assert.True(e.NuevoEmpleado().PuedeVender);

        var ex = Assert.Throws<ReglaNegocioException>(() => e.Comercio.AbrirCaja(e.Admin, 0m));
        Assert.Contains("El administrador no vende ni tiene caja", ex.Message);
        Assert.Throws<ReglaNegocioException>(() => e.Comercio.CerrarCaja(e.Admin, 0m));
        Assert.Throws<ReglaNegocioException>(() => e.Comercio.NuevaVenta(e.Admin));
        // Si un cliente le entrega dinero, se resta de la deuda pero no entra en ninguna caja.
        var cliente = e.Comercio.AnadirCliente(e.Admin, "Ana", "López", 25111222);
        e.Comercio.RegistrarCompraManual(e.Admin, cliente.Dni, 100m, "Fiado");
        e.Comercio.RegistrarPago(e.Admin, cliente.Dni, 100m);
        Assert.Equal(0m, cliente.Deuda);
        Assert.Empty(e.Comercio.Cajas);
    }

    [Fact]
    public void Cerrar_sin_caja_abierta_avisa()
    {
        var e = new Entorno();
        var empleado = e.NuevoEmpleado();
        var ex = Assert.Throws<ReglaNegocioException>(() => e.Comercio.CerrarCaja(empleado, 0m));
        Assert.Contains("No tenés una caja abierta", ex.Message);
    }

    [Fact]
    public void El_cierre_guarda_esperado_contado_y_diferencia()
    {
        var e = new Entorno();
        var (empleado, _) = e.EmpleadoConCaja(inicial: 1000m);
        e.VenderEnEfectivo(empleado, e.NuevoProducto(), 1); // $1500

        var caja = e.Comercio.CerrarCaja(empleado, 2400m);

        Assert.False(caja.EstaAbierta);
        Assert.Equal(2500m, caja.SaldoEsperado);
        Assert.Equal(2400m, caja.EfectivoContado);
        Assert.Equal(-100m, caja.Diferencia);
        Assert.Contains("antes-de-cerrar-caja", e.Respaldo.Motivos);
    }

    [Fact]
    public void Solo_el_efectivo_suma_al_saldo_y_los_otros_medios_se_informan_aparte()
    {
        var e = new Entorno();
        var (empleado, caja) = e.EmpleadoConCaja(inicial: 100m);
        var producto = e.NuevoProducto();
        e.VenderEnEfectivo(empleado, producto, 1);
        var carrito = e.Comercio.NuevaVenta(empleado);
        carrito.AnadirProducto(producto, 1);
        e.Comercio.ConfirmarVenta(empleado, carrito, MedioPago.Transferencia);

        var saldo = caja.CalcularSaldo();
        Assert.Equal(1600m, saldo.SaldoEfectivo);
        Assert.Equal(1500m, saldo.VentasTransferencia);
        Assert.Equal(3000m, saldo.TotalVendido);
    }

    [Fact]
    public void CalcularSaldo_filtra_por_empleado_y_periodo()
    {
        var e = new Entorno();
        var (juan, _) = e.EmpleadoConCaja(30111222, "juan", 0m);
        var (pedro, _) = e.EmpleadoConCaja(30111333, "pedro", 0m);
        var producto = e.NuevoProducto();

        e.VenderEnEfectivo(juan, producto, 1);
        e.Reloj.Avanzar(TimeSpan.FromDays(1));
        e.VenderEnEfectivo(juan, producto, 2);
        e.VenderEnEfectivo(pedro, producto, 1);

        Assert.Equal(4500m, e.Comercio.CalcularSaldo(juan.Dni).VentasEfectivo);
        var hoy = e.Reloj.Ahora.Date;
        Assert.Equal(3000m, e.Comercio.CalcularSaldo(juan.Dni, hoy, hoy.AddDays(1)).VentasEfectivo);
    }

    [Fact]
    public void Modificar_caja_es_solo_del_administrador_y_recalcula_la_diferencia()
    {
        var e = new Entorno();
        var (empleado, caja) = e.EmpleadoConCaja(inicial: 1000m);
        e.Comercio.CerrarCaja(empleado, 1000m);

        Assert.Throws<ReglaNegocioException>(() =>
            e.Comercio.ModificarCaja(empleado, caja.Numero, 900m, null, "error"));

        e.Comercio.ModificarCaja(e.Admin, caja.Numero, 900m, 950m, "Se contó mal");
        Assert.Equal(900m, caja.MontoInicial);
        Assert.Equal(50m, caja.Diferencia);
        Assert.Contains(e.Comercio.ConsultarBitacora(e.Admin), b => b.Accion == "Caja modificada");
    }
}
