namespace StockVentas.Tests.Logica;

/// <summary>
/// Productos por unidad o por kg (en la venta, por kg se escriben gramos), promociones, ajuste de precios por
/// categoría, re-stock con costo y vencimiento, y el orden de la lista de productos.
/// </summary>
public class UnidadMedidaYPromocionesTests
{
    // Queso por kg: costo $ 1.500 el kg y 30% de margen → $ 1.950 el kg.
    private static Producto Queso(Entorno e, decimal stockKg = 5m) =>
        e.NuevoProducto("Queso cremoso", costo: 1500m, margen: 30m, stock: stockKg, unidad: UnidadMedida.Kg);

    // ================= Precio por gramo =================

    [Fact]
    public void El_precio_por_gramo_es_el_precio_por_kg_dividido_1000_sin_redondear()
    {
        Assert.Equal(1.95m, Calculo.PrecioPorGramo(1950m));
        Assert.Equal(1.999m, Calculo.PrecioPorGramo(1999m));      // no se redondea en el cálculo…
        Assert.Equal("$ 2,00", Formato.Moneda(Calculo.PrecioPorGramo(1999m))); // …solo al mostrarlo

        var e = new Entorno();
        var queso = Queso(e);
        Assert.Equal(1950m, queso.PrecioFinal);
        Assert.Equal(1.95m, queso.PrecioPorGramo);
        Assert.True(queso.SeVendePorPeso);
    }

    // ================= Precio por cantidad en los dos modos =================

    [Fact]
    public void Por_unidad_el_precio_por_cantidad_es_cantidad_por_precio_unitario()
    {
        var e = new Entorno();
        var (juan, _) = e.EmpleadoConCaja();
        var yerba = e.NuevoProducto(costo: 1000m, margen: 50m); // $ 1.500
        var carrito = e.Comercio.NuevaVenta(juan);
        carrito.AnadirProducto(yerba, 3);

        var linea = Assert.Single(carrito.Productos);
        Assert.Equal(4500m, linea.Subtotal);
        Assert.Equal("3 u", linea.CantidadTexto);
        Assert.Equal("$ 1.500,00", linea.PrecioUnitarioTexto);
    }

    [Fact]
    public void Por_kg_el_precio_por_cantidad_es_gramos_por_precio_por_gramo()
    {
        var e = new Entorno();
        var (juan, _) = e.EmpleadoConCaja();
        var queso = Queso(e);
        var carrito = e.Comercio.NuevaVenta(juan);
        carrito.AnadirProducto(queso, 250m / 1000m); // 250 gr

        var linea = Assert.Single(carrito.Productos);
        Assert.Equal(250m * queso.PrecioPorGramo, linea.Subtotal); // 487,50
        Assert.Equal(487.5m, linea.Subtotal);
        Assert.Equal("250 gr", linea.CantidadTexto);
        Assert.Equal("$ 1.950,00 / kg", linea.PrecioUnitarioTexto);
        Assert.Equal(UnidadMedida.Kg, linea.UnidadMedida);

        // Se suma a la venta y descuenta los kg del stock.
        var venta = e.Comercio.ConfirmarVenta(juan, carrito, MedioPago.Debito);
        Assert.Equal(487.5m, venta.Total);
        Assert.Equal(4.75m, queso.Cantidad);
        Assert.Contains("250 gr x Queso cremoso", e.Comercio.TicketVenta(venta.NumeroVenta));
        Assert.Contains("$ 1.950,00 / kg", e.Comercio.TicketVenta(venta.NumeroVenta));
    }

    [Fact]
    public void Los_importes_se_redondean_solo_en_el_total()
    {
        var e = new Entorno();
        var (juan, _) = e.EmpleadoConCaja();
        var jamon = e.NuevoProducto("Jamón cocido", costo: 1000m, margen: 99.9m, unidad: UnidadMedida.Kg); // $ 1.999 / kg
        var carrito = e.Comercio.NuevaVenta(juan);
        carrito.AnadirProducto(jamon, 0.333m); // 333 gr × 1,999 = 665,667

        Assert.Equal(665.667m, Assert.Single(carrito.Productos).Subtotal); // la línea no se redondea
        Assert.Equal(665.67m, carrito.Subtotal);                            // el total de la venta sí
    }

    // ================= Validación de la cantidad =================

    [Fact]
    public void Por_unidad_solo_enteros_mayores_a_0_y_por_kg_cualquier_numero_mayor_a_0()
    {
        var e = new Entorno();
        var yerba = e.NuevoProducto();
        var queso = Queso(e);

        Assert.True(yerba.AceptaCantidad(3));
        Assert.False(yerba.AceptaCantidad(1.5m));
        Assert.False(yerba.AceptaCantidad(0));
        Assert.True(queso.AceptaCantidad(0.0005m)); // medio gramo
        Assert.False(queso.AceptaCantidad(0));
        Assert.False(queso.AceptaCantidad(-1));

        var (juan, _) = e.EmpleadoConCaja();
        var carrito = e.Comercio.NuevaVenta(juan);
        var ex = Assert.Throws<ReglaNegocioException>(() => carrito.AnadirProducto(yerba, 1.5m));
        Assert.Contains("número entero", ex.Message);
        Assert.Throws<ReglaNegocioException>(() => carrito.AnadirProducto(queso, 0));
        ex = Assert.Throws<ReglaNegocioException>(() => carrito.AnadirProducto(queso, 6m)); // hay 5 kg
        Assert.Contains("Quedan 5 kg (5.000 gr)", ex.Message);
    }

    [Fact]
    public void Solo_entran_numeros_mientras_se_escribe_la_cantidad()
    {
        Assert.Equal("12", Entradas.SoloNumeros("dD12", conDecimales: false));
        Assert.Equal("125", Entradas.SoloNumeros("12,5", conDecimales: false));   // por unidad no hay decimales
        Assert.Equal("12,53", Entradas.SoloNumeros("1x2.5,3", conDecimales: true)); // una sola coma; el punto pasa a coma
        Assert.Equal(string.Empty, Entradas.SoloNumeros("abc", conDecimales: true));

        Assert.True(Entradas.TryNumero("250,5", out var gramos));
        Assert.Equal(250.5m, gramos);
        Assert.False(Entradas.TryNumero("dD", out _));
    }

    [Fact]
    public void El_stock_por_unidad_es_entero_y_no_se_pasa_a_unidad_con_kg_sueltos()
    {
        var e = new Entorno();
        Assert.Throws<ReglaNegocioException>(() => e.NuevoProducto("Galletitas", stock: 2.5m));

        var queso = Queso(e, stockKg: 2.5m);
        var datos = new DatosProducto(queso.Descripcion, queso.Categoria, queso.Proveedor, queso.PrecioCosto, queso.MargenGanancia,
            UnidadMedida: UnidadMedida.Unidad);
        var ex = Assert.Throws<ReglaNegocioException>(() => e.Comercio.ModificarProducto(e.Admin, queso.Codigo, datos));
        Assert.Contains("stock tiene que ser un número entero", ex.Message);
        Assert.Equal(UnidadMedida.Kg, queso.UnidadMedida); // no cambió nada
    }

    // ================= Promociones =================

    [Fact]
    public void La_promocion_baja_el_precio_que_se_cobra_y_queda_en_la_venta()
    {
        var e = new Entorno();
        var (juan, _) = e.EmpleadoConCaja();
        var yerba = e.NuevoProducto(costo: 1000m, margen: 50m); // $ 1.500

        Assert.Throws<ReglaNegocioException>(() => e.Comercio.AplicarPromocion(juan, yerba.Codigo, 10m)); // solo el administrador
        Assert.Throws<ReglaNegocioException>(() => e.Comercio.AplicarPromocion(e.Admin, yerba.Codigo, 100m));

        e.Comercio.AplicarPromocion(e.Admin, yerba.Codigo, 10m);
        Assert.Equal(1500m, yerba.PrecioFinal);
        Assert.Equal(1350m, yerba.PrecioConPromocion);

        var venta = e.VenderEnEfectivo(juan, yerba, 2);
        Assert.Equal(2700m, venta.Total);
        Assert.Equal(10m, Assert.Single(venta.Productos).PorcentajePromocion);
        Assert.Contains("Promoción -10% incluida", e.Comercio.TicketVenta(venta.NumeroVenta));

        Assert.Equal(1, e.Comercio.QuitarPromociones(e.Admin));
        Assert.Equal(1500m, yerba.PrecioConPromocion);
        Assert.Equal(2700m, venta.Total); // la venta ya hecha no cambia
    }

    // ================= Ajuste de precios por categoría =================

    [Fact]
    public void El_ajuste_por_categoria_cambia_el_precio_y_deja_el_costo()
    {
        var e = new Entorno();
        var coca = e.NuevoProducto("Coca Cola 1.5 Lts", costo: 2000m, margen: 50m, categoria: "Bebidas"); // $ 3.000
        var agua = e.NuevoProducto("Agua 2 L", costo: 500m, margen: 100m, categoria: "Bebidas");          // $ 1.000
        var yerba = e.NuevoProducto(costo: 1000m, margen: 50m);                                           // Almacén

        var ajustados = e.Comercio.AjustarPreciosDeCategoria(e.Admin, "bebidas", 10m);

        Assert.Equal(2, ajustados.Count);
        Assert.Equal(3300m, coca.PrecioFinal);
        Assert.Equal(2000m, coca.PrecioCosto);
        Assert.Equal(1100m, agua.PrecioFinal);
        Assert.Equal(1500m, yerba.PrecioFinal); // otra categoría: no cambia
        Assert.Contains("antes-de-ajustar-precios", e.Respaldo.Motivos);
        Assert.Contains(e.Comercio.ConsultarBitacora(e.Admin), b => b.Accion == "Ajuste de precios");
    }

    [Fact]
    public void Si_algun_producto_quedaria_por_debajo_del_costo_no_se_ajusta_ninguno()
    {
        var e = new Entorno();
        var coca = e.NuevoProducto("Coca Cola 1.5 Lts", costo: 2000m, margen: 50m, categoria: "Bebidas"); // baja a 1.800: ok
        var agua = e.NuevoProducto("Agua 2 L", costo: 900m, margen: 10m, categoria: "Bebidas");           // baja a 891: < costo

        var ex = Assert.Throws<ReglaNegocioException>(() => e.Comercio.AjustarPreciosDeCategoria(e.Admin, "Bebidas", -40m));

        Assert.Contains("«Agua 2 L»", ex.Message);
        Assert.Equal(3000m, coca.PrecioFinal); // no se cambió ninguno
        Assert.Equal(990m, agua.PrecioFinal);
        Assert.Throws<ReglaNegocioException>(() => e.Comercio.AjustarPreciosDeCategoria(e.Admin, "Bebidas", 0m));
        Assert.Throws<ReglaNegocioException>(() => e.Comercio.AjustarPreciosDeCategoria(e.Admin, "Cotillón", 10m));
    }

    // ================= Re-stock con costo y vencimiento =================

    [Fact]
    public void El_restock_suma_stock_y_puede_cambiar_el_costo_y_el_vencimiento()
    {
        var e = new Entorno();
        var queso = Queso(e, stockKg: 2m);

        e.Comercio.ReponerStock(e.Admin, queso.Codigo, 3.5m, nuevoCosto: 1600m, nuevaFechaVencimiento: new DateTime(2027, 1, 15));

        Assert.Equal(5.5m, queso.Cantidad);
        Assert.Equal(1600m, queso.PrecioCosto);
        Assert.Equal(2080m, queso.PrecioFinal); // mismo margen (30%)
        Assert.Equal(new DateTime(2027, 1, 15), queso.FechaVencimiento);
        var registro = Assert.Single(e.Comercio.ConsultarBitacora(e.Admin), b => b.Accion == "Re-stock");
        Assert.Contains("Ingresaron 3,5 kg", registro.Detalle);
    }

    // ================= Orden de la lista =================

    [Fact]
    public void La_lista_va_en_orden_alfabetico_y_las_medidas_de_menor_a_mayor()
    {
        var desordenados = new[]
        {
            "Coca Cola Retornable 2.25 Lts", "Coca Cola 3 Lts", "Coca Cola 1.5 Lts", "Coca Cola Retornable 1.5 Lts",
            "Coca Cola 500 Ml", "Coca Cola 2.25 Lts", "Agua mineral 2 L"
        };

        var ordenados = desordenados.OrderBy(d => d, OrdenProductos.Instancia).ToArray();

        Assert.Equal(new[]
        {
            "Agua mineral 2 L", "Coca Cola 500 Ml", "Coca Cola 1.5 Lts", "Coca Cola 2.25 Lts", "Coca Cola 3 Lts",
            "Coca Cola Retornable 1.5 Lts", "Coca Cola Retornable 2.25 Lts"
        }, ordenados);

        // También con pesos y números sueltos.
        Assert.True(OrdenProductos.Instancia.Compare("Fideos 500 g", "Fideos 1 kg") < 0);
        Assert.True(OrdenProductos.Instancia.Compare("Pilas AA x 4", "Pilas AA x 12") < 0);
    }
}
