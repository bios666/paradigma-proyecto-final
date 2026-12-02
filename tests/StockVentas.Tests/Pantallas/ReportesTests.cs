namespace StockVentas.Tests.Pantallas;

/// <summary>
/// Reporte del administrador: más y menos vendidos con importes, fallidos, devoluciones, ventas canceladas
/// y productos sin vender ya vencidos. También que el ticket no muestre quién atendió ni el cliente.
/// </summary>
public class ReportesTests
{
    private static Producto Producto(EntornoPantallas e, string descripcion, decimal costo, int stock, DateTime? vence = null) =>
        e.Servicios.Ejecutar(c => c.AnadirProducto(e.Admin,
            new DatosProducto(descripcion, "Almacén", "Proveedor SA", costo, 50m, CantidadInicial: stock, FechaVencimiento: vence)));

    private static Venta Vender(EntornoPantallas e, Empleado quien, params (Producto Producto, int Cantidad)[] lineas)
    {
        var carrito = e.Servicios.Comercio.NuevaVenta(quien);
        foreach (var (producto, cantidad) in lineas)
            carrito.AnadirProducto(e.Servicios.Comercio.BuscarProducto(producto.Codigo)!, cantidad);
        return e.Servicios.Ejecutar(c => c.ConfirmarVenta(quien, carrito, MedioPago.Efectivo, null, 1_000_000m));
    }

    [Fact]
    public async Task El_reporte_muestra_todo_lo_pedido()
    {
        using var e = new EntornoPantallas();
        var yerba = Producto(e, "Yerba", 1000m, 50);      // precio 1500
        var azucar = Producto(e, "Azúcar", 600m, 50);     // precio 900
        var fideos = Producto(e, "Fideos", 400m, 50);     // precio 600
        Producto(e, "Sal", 200m, 10);                     // no se vende
        Producto(e, "Yogur", 500m, 6, vence: DateTime.Today.AddDays(-3)); // vencido sin vender
        var juan = e.CrearEmpleado();
        await e.AbrirCajaDe(juan);

        Vender(e, juan, (yerba, 5), (azucar, 1));
        Vender(e, juan, (azucar, 2), (fideos, 1));
        var devuelta = Vender(e, juan, (fideos, 3));
        var fallida = Vender(e, juan, (yerba, 1));
        e.Servicios.Ejecutar(c => c.CancelarVenta(juan, devuelta.NumeroVenta, MotivoCancelacion.Devolucion, "No le gustó"));
        e.Servicios.Ejecutar(c => c.CancelarVenta(juan, fallida.NumeroVenta, MotivoCancelacion.Fallido));
        e.EntrarComo(e.Admin);

        var r = new ReportesViewModel(e.Contexto);

        // Más vendidos: por unidades, con su importe (las canceladas no cuentan).
        Assert.Equal(new[] { "1. Yerba", "2. Azúcar", "3. Fideos" }, r.MasVendidos.Select(f => f.Titulo));
        Assert.Equal(new FilaReporte("1. Yerba", "5 unidades", Formato.Moneda(7500m)), r.MasVendidos[0]);
        Assert.Equal(new FilaReporte("2. Azúcar", "3 unidades", Formato.Moneda(2700m)), r.MasVendidos[1]);
        Assert.Contains(Formato.Moneda(7500m + 2700m + 600m), r.ResumenMasVendidos);

        // Menos vendidos: primero los que no se vendieron.
        Assert.Equal("Sal", r.MenosVendidos[0].Titulo);
        Assert.Equal("Sin ventas", r.MenosVendidos[0].Detalle);
        Assert.Contains(r.MenosVendidos, f => f.Titulo == "Yogur");
        Assert.Equal("Yerba", r.MenosVendidos.Last().Titulo);

        // Fallidos.
        var fallido = Assert.Single(r.Fallidos);
        Assert.Equal("Yerba × 1", fallido.Titulo);
        Assert.Equal("costo " + Formato.Moneda(1000m), fallido.Valor);

        // Devoluciones: qué volvió, de qué venta y quién la había hecho.
        var devolucion = Assert.Single(r.Devoluciones);
        Assert.Equal("Fideos × 3", devolucion.Titulo);
        Assert.Contains($"venta N° {devuelta.NumeroVenta} · vendió Juan Pérez", devolucion.Detalle);
        Assert.Equal(Formato.Moneda(1800m), devolucion.Valor);
        Assert.Contains("3 unidades volvieron al stock", r.ResumenDevoluciones);

        // Ventas canceladas: todas, con su motivo.
        Assert.Equal(2, r.Canceladas.Count);
        Assert.Contains(r.Canceladas, f => f.Titulo == $"Venta N° {devuelta.NumeroVenta} · Devolución" && f.Detalle.Contains("Nota: No le gustó"));
        Assert.Contains(r.Canceladas, f => f.Titulo == $"Venta N° {fallida.NumeroVenta} · Fallido");
        Assert.Contains("2 venta(s) cancelada(s) por " + Formato.Moneda(1800m + 1500m), r.ResumenCanceladas);
        Assert.Contains("devolución 1, fallido 1", r.ResumenCanceladas);

        // Productos sin vender, ya vencidos.
        var vencido = Assert.Single(r.VencidosSinVender);
        Assert.Equal("Yogur × 6", vencido.Titulo);
        Assert.Equal("costo " + Formato.Moneda(3000m), vencido.Valor);
        Assert.Contains("6 unidades vencidas sin vender", r.ResumenVencidos);
    }

    [Fact]
    public void Sin_movimientos_el_reporte_lo_dice_en_cada_seccion()
    {
        using var e = new EntornoPantallas();
        e.EntrarComo(e.Admin);
        var r = new ReportesViewModel(e.Contexto);

        Assert.Empty(r.MasVendidos);
        Assert.Equal("No hubo ventas en el período.", r.ResumenMasVendidos);
        Assert.Equal("No hubo productos fallidos en el período.", r.ResumenFallidos);
        Assert.Equal("No hubo devoluciones en el período.", r.ResumenDevoluciones);
        Assert.Equal("No hubo ventas canceladas en el período.", r.ResumenCanceladas);
        Assert.Equal("No hay productos vencidos en stock.", r.ResumenVencidos);
    }

    [Fact]
    public async Task El_ticket_no_muestra_quien_atendio_ni_el_cliente()
    {
        using var e = new EntornoPantallas();
        var yerba = Producto(e, "Yerba", 1000m, 10);
        var juan = e.CrearEmpleado();
        await e.AbrirCajaDe(juan);
        var cliente = e.Servicios.Ejecutar(c => c.AnadirCliente(e.Admin, "Ana", "López", 20111222));
        var carrito = e.Servicios.Comercio.NuevaVenta(juan);
        carrito.AnadirProducto(e.Servicios.Comercio.BuscarProducto(yerba.Codigo)!, 1);
        var venta = e.Servicios.Ejecutar(c => c.ConfirmarVenta(juan, carrito, MedioPago.Transferencia, cliente.Dni));

        var ticket = e.Servicios.Comercio.TicketVenta(venta.NumeroVenta);

        Assert.DoesNotContain("Atendió", ticket);
        Assert.DoesNotContain("Cliente", ticket);
        Assert.DoesNotContain("Juan Pérez", ticket);
        Assert.DoesNotContain("Ana López", ticket);
        Assert.Contains("TOTAL", ticket);
        Assert.Contains("Transferencia", ticket); // el medio de pago sí aparece
    }

    [Fact]
    public async Task Una_venta_en_cuenta_corriente_no_tiene_comprobante_de_pago()
    {
        using var e = new EntornoPantallas();
        var yerba = Producto(e, "Yerba", 1000m, 10);
        var juan = e.CrearEmpleado();
        await e.AbrirCajaDe(juan);
        var cliente = e.Servicios.Ejecutar(c => c.AnadirCliente(e.Admin, "Ana", "López", 20111222));
        var carrito = e.Servicios.Comercio.NuevaVenta(juan);
        carrito.AnadirProducto(e.Servicios.Comercio.BuscarProducto(yerba.Codigo)!, 1);
        var venta = e.Servicios.Ejecutar(c => c.ConfirmarVenta(juan, carrito, MedioPago.CuentaCorriente, cliente.Dni));

        Assert.False(venta.TieneComprobante);
        var ex = Assert.Throws<ReglaNegocioException>(() => e.Servicios.Comercio.TicketVenta(venta.NumeroVenta));
        Assert.Contains("no generan comprobante", ex.Message);

        // El administrador tampoco ve «Ver ticket» en el historial.
        e.EntrarComo(e.Admin);
        var historial = new HistorialViewModel(e.Contexto);
        Assert.False(Assert.Single(historial.Filas).TieneTicket);
    }
}
