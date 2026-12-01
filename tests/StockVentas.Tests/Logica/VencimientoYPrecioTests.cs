namespace StockVentas.Tests.Logica;

/// <summary>Precio final ↔ margen, y avisos de vencimiento (productos vencidos, por vencer y quién vendió uno vencido).</summary>
public class VencimientoYPrecioTests
{
    // El reloj de las pruebas marca el 02/11/2026 a las 9:00.
    private static Producto ConVencimiento(Entorno e, string descripcion, DateTime? vence, int diasAviso = 7, int stock = 10) =>
        e.Comercio.AnadirProducto(e.Admin, new DatosProducto(descripcion, "Almacén", "Proveedor SA", 1000m, 50m,
            CantidadInicial: stock, FechaVencimiento: vence, DiasAvisoVencimiento: diasAviso));

    [Theory]
    [InlineData(1100, 1500)]
    [InlineData(1000, 1500)]
    [InlineData(333.33, 999.99)]
    [InlineData(987654.32, 1234567.89)]
    public void El_margen_calculado_desde_el_precio_final_devuelve_exactamente_ese_precio(decimal costo, decimal precioFinal)
    {
        var margen = Calculo.MargenPara(costo, precioFinal);
        Assert.Equal(precioFinal, Calculo.PrecioFinal(costo, margen));
    }

    [Fact]
    public void Sin_costo_no_se_puede_calcular_el_margen() =>
        Assert.Throws<ReglaNegocioException>(() => Calculo.MargenPara(0m, 1500m));

    [Fact]
    public void El_producto_sabe_si_esta_vencido_o_por_vencer()
    {
        var e = new Entorno();
        var hoy = e.Reloj.Ahora;
        var vencido = ConVencimiento(e, "Leche", hoy.AddDays(-1));
        var venceHoy = ConVencimiento(e, "Yogur", hoy.Date);
        var porVencer = ConVencimiento(e, "Queso", hoy.AddDays(7), diasAviso: 7);
        var lejos = ConVencimiento(e, "Arroz", hoy.AddDays(8), diasAviso: 7);
        var sinFecha = ConVencimiento(e, "Sal", null);

        Assert.True(vencido.EstaVencido(hoy));
        Assert.False(venceHoy.EstaVencido(hoy));     // el mismo día en que vence todavía se puede vender
        Assert.True(venceHoy.EstaPorVencer(hoy));
        Assert.Equal(0, venceHoy.DiasParaVencer(hoy));
        Assert.True(porVencer.EstaPorVencer(hoy));
        Assert.False(lejos.EstaPorVencer(hoy));
        Assert.False(sinFecha.EstaVencido(hoy) || sinFecha.EstaPorVencer(hoy));
        Assert.Null(sinFecha.DiasParaVencer(hoy));
    }

    [Fact]
    public void Los_avisos_de_vencimiento_son_los_productos_con_stock_ordenados_por_fecha()
    {
        var e = new Entorno();
        var hoy = e.Reloj.Ahora;
        ConVencimiento(e, "Queso", hoy.AddDays(3));
        ConVencimiento(e, "Leche", hoy.AddDays(-2));
        ConVencimiento(e, "Sin stock", hoy.AddDays(-5), stock: 0);   // ya no se tiene: no avisa
        ConVencimiento(e, "Arroz", hoy.AddDays(60));
        ConVencimiento(e, "Aviso corto", hoy.AddDays(3), diasAviso: 1); // todavía no entra en su aviso

        Assert.Equal(new[] { "Leche", "Queso" }, e.Comercio.AvisosDeVencimiento.Select(p => p.Descripcion));
    }

    [Fact]
    public void Los_dias_de_aviso_no_pueden_ser_negativos()
    {
        var e = new Entorno();
        Assert.Throws<ReglaNegocioException>(() => ConVencimiento(e, "Leche", e.Reloj.Ahora, diasAviso: -1));
    }

    [Fact]
    public void Vender_un_producto_vencido_se_permite_pero_queda_en_advertencias_con_quien_lo_vendio()
    {
        var e = new Entorno();
        var (juan, _) = e.EmpleadoConCaja();
        var vencido = ConVencimiento(e, "Leche entera", e.Reloj.Ahora.AddDays(-3));
        var bueno = ConVencimiento(e, "Arroz", e.Reloj.Ahora.AddDays(30));

        e.VenderEnEfectivo(juan, bueno, 1);
        Assert.Empty(e.Comercio.Advertencias(e.Admin));

        var venta = e.VenderEnEfectivo(juan, vencido, 2);

        var aviso = Assert.Single(e.Comercio.Advertencias(e.Admin));
        Assert.Equal(Comercio.AccionVentaVencido, aviso.Accion);
        Assert.Equal("Juan Pérez", aviso.Usuario);
        Assert.Contains("Juan Pérez vendió «Leche entera» × 2", aviso.Detalle);
        Assert.Contains($"venta N° {venta.NumeroVenta}", aviso.Detalle);
        Assert.Contains("venció el 30/10/2026", aviso.Detalle);
        Assert.Equal(8, vencido.Cantidad); // la venta se hizo
    }
}
