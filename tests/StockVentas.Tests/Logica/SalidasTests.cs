namespace StockVentas.Tests.Logica;

/// <summary>Salidas de dinero: el empleado retira efectivo de su caja con monto y motivo.</summary>
public class SalidasTests
{
    [Fact]
    public void La_salida_se_descuenta_del_efectivo_que_deberia_haber()
    {
        var e = new Entorno();
        var (juan, caja) = e.EmpleadoConCaja(inicial: 1000m);
        e.VenderEnEfectivo(juan, e.NuevoProducto(), 1); // + $ 1.500

        var salida = e.Comercio.RegistrarSalida(juan, 600m, "  Pago al proveedor de pan ");

        Assert.Equal("Pago al proveedor de pan", salida.Motivo);
        Assert.Equal(juan.Dni, salida.DniEmpleado);
        Assert.Same(salida, Assert.Single(caja.Salidas));
        var saldo = caja.CalcularSaldo();
        Assert.Equal(600m, saldo.SalidasDinero);
        Assert.Equal(1000m + 1500m - 600m, saldo.SaldoEfectivo);
        Assert.Equal(1500m, saldo.TotalVendido); // las salidas no son ventas
        Assert.Contains(e.Comercio.ConsultarBitacora(e.Admin), b => b.Accion == "Salida de dinero" && b.Detalle.Contains("proveedor de pan"));

        // Al cerrar, lo esperado ya tiene la salida descontada.
        var cerrada = e.Comercio.CerrarCaja(juan, 1900m);
        Assert.Equal(1900m, cerrada.SaldoEsperado);
        Assert.Equal(0m, cerrada.Diferencia);
    }

    [Fact]
    public void Pide_monto_motivo_y_caja_abierta_y_no_deja_sacar_mas_de_lo_que_hay()
    {
        var e = new Entorno();
        var juan = e.NuevoEmpleado();
        var ex = Assert.Throws<ReglaNegocioException>(() => e.Comercio.RegistrarSalida(juan, 100m, "Cambio"));
        Assert.Contains("abrir tu caja", ex.Message);

        var caja = e.Comercio.AbrirCaja(juan, 500m);
        Assert.Throws<ReglaNegocioException>(() => e.Comercio.RegistrarSalida(juan, 0m, "Cambio"));
        Assert.Contains("motivo", Assert.Throws<ReglaNegocioException>(() => e.Comercio.RegistrarSalida(juan, 100m, " ")).Message);
        ex = Assert.Throws<ReglaNegocioException>(() => e.Comercio.RegistrarSalida(juan, 800m, "Pago"));
        Assert.Contains("no se puede retirar", ex.Message);
        Assert.Empty(caja.Salidas);

        // El administrador no tiene caja.
        Assert.Throws<ReglaNegocioException>(() => e.Comercio.RegistrarSalida(e.Admin, 100m, "Pago"));
    }
}
