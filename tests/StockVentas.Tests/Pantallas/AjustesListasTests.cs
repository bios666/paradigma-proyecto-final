namespace StockVentas.Tests.Pantallas;

/// <summary>
/// Listas sin números de venta ni de caja (solo fecha y hora), el motivo de la última corrección de una caja y el orden
/// de las advertencias (de la más vieja a la más nueva).
/// </summary>
public class AjustesListasTests
{
    [Fact]
    public async Task Las_ventas_se_ven_por_fecha_y_hora_sin_numero()
    {
        using var e = new EntornoPantallas();
        e.CrearProducto(codigoBarras: "111");
        var juan = e.CrearEmpleado();
        await e.AbrirCajaDe(juan);
        var venta = new NuevaVentaViewModel(e.Contexto);
        await EntornoPantallas.Agregar(venta, "111");
        venta.MontoRecibidoTexto = "5000";
        await venta.ConfirmarCommand.ExecuteAsync(null);
        var hecha = Assert.Single(e.Servicios.Comercio.Ventas);

        var historial = new VentasViewModel(e.Contexto, ModoVentas.Historial);
        var fila = Assert.Single(historial.Filas);
        Assert.Equal(Formato.Fecha(hecha.FechaVenta), fila.Titulo);
        Assert.DoesNotContain("N°", fila.Titulo);

        // Al cancelarla, los mensajes también hablan de la fecha y la hora.
        var cancelar = new VentasViewModel(e.Contexto, ModoVentas.Cancelar);
        await Assert.Single(cancelar.Filas).CancelarCommand.ExecuteAsync(null);
        Assert.DoesNotContain("N°", cancelar.TituloCancelacion);
        await cancelar.ConfirmarCancelacionCommand.ExecuteAsync(null);
        Assert.Contains($"La venta del {Formato.Fecha(hecha.FechaVenta)} se canceló", cancelar.MensajeOk);

        e.EntrarComo(e.Admin);
        Assert.DoesNotContain("N°", Assert.Single(new HistorialViewModel(e.Contexto).Filas).Titulo);
    }

    [Fact]
    public async Task El_historial_de_cajas_muestra_fecha_y_hora_y_el_motivo_de_la_ultima_correccion()
    {
        using var e = new EntornoPantallas();
        var juan = e.CrearEmpleado();
        await e.AbrirCajaDe(juan, "1000");
        e.Servicios.Ejecutar(c => c.CerrarCaja(juan, 900m));
        var caja = Assert.Single(e.Servicios.Comercio.Cajas);
        e.EntrarComo(e.Admin);

        var cajas = new CajasViewModel(e.Contexto);
        var fila = Assert.Single(cajas.Cerradas);
        Assert.Equal(Formato.Fecha(caja.FechaApertura), fila.Titulo); // sin «Caja N°»
        Assert.StartsWith(juan.NombreCompleto, fila.Fechas);
        Assert.False(fila.HayCorreccion);

        await Corregir(cajas, "950", "Faltaba contar las monedas");
        Assert.DoesNotContain("N°", cajas.MensajeOk);
        Assert.Contains("Motivo: Faltaba contar las monedas", Assert.Single(cajas.Cerradas).Correccion);

        // Una corrección nueva reemplaza el motivo anterior.
        await Corregir(cajas, "1000", "Había un billete de 50 en el cajón");
        var corregida = Assert.Single(cajas.Cerradas);
        Assert.Contains("Motivo: Había un billete de 50 en el cajón", corregida.Correccion);
        Assert.DoesNotContain("monedas", corregida.Correccion);
        Assert.Equal("Había un billete de 50 en el cajón", new Contenedor(e.Rutas).Comercio.Cajas.Single().MotivoCorreccion);
    }

    private static async Task Corregir(CajasViewModel cajas, string contado, string motivo)
    {
        await cajas.Cerradas.Single().CorregirCommand.ExecuteAsync(null);
        Assert.DoesNotContain("N°", cajas.TituloCorreccion);
        cajas.CorregirContadoTexto = contado;
        cajas.MotivoCorreccion = motivo;
        await cajas.GuardarCorreccionCommand.ExecuteAsync(null);
    }

    [Fact]
    public async Task Las_advertencias_van_de_la_mas_vieja_a_la_mas_nueva()
    {
        using var e = new EntornoPantallas();
        var hoy = e.Servicios.Comercio.Ahora.Date;
        e.Servicios.Ejecutar(c => c.AnadirProducto(e.Admin, new DatosProducto("Yogur", "Almacén", "Prov", 100m, 50m,
            CantidadInicial: 5, FechaVencimiento: hoy.AddDays(-10), UmbralPocoStock: 1)));   // vencido hace 10 días
        e.Servicios.Ejecutar(c => c.AnadirProducto(e.Admin, new DatosProducto("Leche", "Almacén", "Prov", 100m, 50m,
            CantidadInicial: 5, FechaVencimiento: hoy.AddDays(2), UmbralPocoStock: 1)));     // vence en 2 días
        Assert.Throws<ReglaNegocioException>(() => e.Servicios.Comercio.IniciarSesionAdministrador("mal")); // intento de hoy
        e.Servicios.Guardar();
        e.EntrarComo(e.Admin);

        var shell = new ShellViewModel(e.Contexto);

        Assert.Equal(new[] { "Producto vencido", "Intento fallido", "Producto por vencer" }, shell.Advertencias.Select(a => a.Titulo));
        await Task.CompletedTask;
    }
}
