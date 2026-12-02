namespace StockVentas.Tests.Pantallas;

/// <summary>
/// Productos con pestañas (Listado, Dar de Alta, Dar de Baja, Modificar, Restock), unidad de medida (Unidad o Kg)
/// con su precio por gramo, el panel de la venta en gramos y la pantalla «Precios y promociones».
/// </summary>
public class ProductosYPreciosTests
{
    private static ProductosViewModel Productos(EntornoPantallas e)
    {
        e.EntrarComo(e.Admin);
        return new ProductosViewModel(e.Contexto);
    }

    private static OpcionUnidad Kg(ProductosViewModel p) => p.Unidades.Single(u => u.Unidad == UnidadMedida.Kg);

    // ================= Stock mínimo (para la alerta de poco stock) =================

    [Fact]
    public async Task Al_dar_de_alta_se_escribe_el_stock_minimo_y_al_llegar_aparece_la_alerta()
    {
        using var e = new EntornoPantallas();
        var p = Productos(e);
        p.VerAltaCommand.Execute(null);
        Assert.Equal("5", p.StockMinimoTexto);                 // valor inicial
        Assert.Equal("Stock mínimo para el aviso (unidades)", p.EtiquetaStockMinimo);
        p.Descripcion = "Coca Cola 375ml";
        p.Categoria = "Bebidas";
        p.Proveedor = "Coca Cola";
        p.CostoTexto = "1200";
        p.MargenTexto = "40";
        p.StockInicialTexto = "15";

        p.StockMinimoTexto = "muchas";
        await p.CrearCommand.ExecuteAsync(null);
        Assert.Contains("stock mínimo", p.MensajeError);
        p.StockMinimoTexto = "2,5";                            // por unidad tiene que ser entero
        await p.CrearCommand.ExecuteAsync(null);
        Assert.Contains("stock mínimo", p.MensajeError);

        p.StockMinimoTexto = "15";
        await p.CrearCommand.ExecuteAsync(null);
        Assert.Null(p.MensajeError);
        Assert.Equal("5", p.StockMinimoTexto);                 // el formulario vuelve al valor inicial
        var coca = Assert.Single(new Contenedor(e.Rutas).Comercio.BuscarProductos("Coca"));
        Assert.Equal(15m, coca.UmbralPocoStock);

        // Con 15 en stock y mínimo 15 ya avisa en ⚠️ Advertencias.
        var shell = new ShellViewModel(e.Contexto);
        var aviso = Assert.Single(shell.Advertencias);
        Assert.Equal("Producto con poco stock", aviso.Titulo);
        Assert.Equal("Stock mínimo: 15 unidades", aviso.Fecha);
        Assert.Contains("Coca Cola 375ml", aviso.Detalle);
        Assert.Contains("quedan 15 unidades", aviso.Detalle);
        Assert.False(aviso.EsGrave);
        Assert.Equal(1, shell.CantidadNuevas);
        Assert.Equal("Productos con poco stock: 1. Sin stock: 0.", shell.ResumenStock);
    }

    [Fact]
    public async Task Al_modificar_se_ve_y_se_cambia_el_stock_minimo_y_por_kg_acepta_decimales()
    {
        using var e = new EntornoPantallas();
        e.CrearProducto("Queso cremoso", unidad: UnidadMedida.Kg, stock: 4);
        var p = Productos(e);

        await EntornoPantallas.Elegir(p, "Queso");
        Assert.Equal("5", p.StockMinimoTexto);
        Assert.Equal("Stock mínimo para el aviso (kg)", p.EtiquetaStockMinimo);

        p.StockMinimoTexto = "1,5";
        await p.ConfirmarModificacionCommand.ExecuteAsync(null);

        Assert.Null(p.MensajeError);
        var queso = new Contenedor(e.Rutas).Comercio.BuscarProductos("Queso").Single();
        Assert.Equal(1.5m, queso.UmbralPocoStock);
        Assert.False(queso.TienePocoStock); // 4 kg > 1,5 kg
    }

    // ================= Lista de productos para dar de baja, modificar y reponer =================

    [Fact]
    public async Task Dar_de_baja_y_modificar_muestran_la_lista_de_productos_disponibles()
    {
        using var e = new EntornoPantallas();
        e.CrearProducto("Yerba 1 kg");
        e.CrearProducto("Azúcar 1 kg");
        e.CrearProducto("Arroz 1 kg");
        var p = Productos(e);

        p.VerBajaCommand.Execute(null);
        Assert.True(p.MostrarListaElegir);
        Assert.True(p.MostrarBuscador);
        Assert.Equal(new[] { "Arroz 1 kg", "Azúcar 1 kg", "Yerba 1 kg" }, p.Sugerencias.Select(s => s.Descripcion));

        p.Busqueda = "yerba";                                  // el buscador filtra la lista
        await Assert.Single(p.Sugerencias).ElegirCommand.ExecuteAsync(null);
        Assert.True(p.MostrarBaja);
        Assert.False(p.MostrarListaElegir);
        Assert.True(p.MostrarElegirOtro);

        p.ElegirOtroCommand.Execute(null);                     // vuelve a la lista sin dar de baja nada
        Assert.True(p.MostrarListaElegir);
        Assert.False(p.HayElegido);

        p.VerModificarCommand.Execute(null);
        Assert.Equal(3, p.Sugerencias.Count);
        await p.Sugerencias.First().ElegirCommand.ExecuteAsync(null);
        Assert.True(p.MostrarFormulario);
        Assert.Equal("Arroz 1 kg", p.Descripcion);
    }

    [Fact]
    public async Task Restock_muestra_la_lista_de_productos_y_se_elige_de_ahi()
    {
        using var e = new EntornoPantallas();
        e.CrearProducto("Yerba 1 kg", stock: 10);
        e.CrearProducto("Azúcar 1 kg");
        var p = Productos(e);

        p.VerRestockCommand.Execute(null);
        Assert.True(p.HayRestockSugerencias);
        Assert.Equal(2, p.RestockSugerencias.Count);
        Assert.Contains("Elegí el producto de la lista", p.RestockMensaje);

        await p.RestockSugerencias.Single(s => s.Descripcion == "Yerba 1 kg").ElegirCommand.ExecuteAsync(null);
        Assert.True(p.RestockEncontrado);
        Assert.False(p.HayRestockSugerencias);
        p.RestockCantidadTexto = "5";
        await p.ConfirmarRestockCommand.ExecuteAsync(null);

        Assert.Equal(15m, e.Servicios.Comercio.BuscarProductos("Yerba").Single().Cantidad);
        Assert.True(p.HayRestockSugerencias);                  // vuelve a la lista para el próximo
        Assert.False(p.RestockEncontrado);

        await p.RestockSugerencias.First().ElegirCommand.ExecuteAsync(null);
        p.ElegirOtroRestockCommand.Execute(null);              // «Elegir otro producto»
        Assert.False(p.RestockEncontrado);
        Assert.Equal(2, p.RestockSugerencias.Count);
    }

    // ================= Dar de alta por kg =================

    [Fact]
    public void Por_kg_cambian_las_etiquetas_y_el_precio_por_gramo_se_calcula_solo()
    {
        using var e = new EntornoPantallas();
        var p = Productos(e);
        p.VerAltaCommand.Execute(null);
        Assert.Equal(new[] { "Unidad", "Kg" }, p.Unidades.Select(u => u.Nombre));
        Assert.Equal("Precio de venta por unidad", p.EtiquetaPrecio);
        Assert.False(p.PorPeso);

        p.UnidadElegida = Kg(p);
        Assert.True(p.PorPeso);
        Assert.Equal("Precio de costo por kg", p.EtiquetaCosto);
        Assert.Equal("Precio de venta por kg", p.EtiquetaPrecio);

        // Se recalcula con el costo, con el margen y con el precio de venta.
        p.CostoTexto = "1500";
        p.MargenTexto = "30";
        Assert.Equal("1950", p.PrecioFinalTexto);
        Assert.Equal("$ 1,95", p.PrecioPorGramoTexto);
        p.CostoTexto = "2000";
        Assert.Equal("$ 2,60", p.PrecioPorGramoTexto);
        p.PrecioFinalTexto = "3000";
        Assert.Equal("$ 3,00", p.PrecioPorGramoTexto);

        // De vuelta a «Unidad»: se oculta el precio por gramo y vuelven las etiquetas.
        p.UnidadElegida = p.Unidades[0];
        Assert.Equal(string.Empty, p.PrecioPorGramoTexto);
        Assert.Equal("Precio de venta por unidad", p.EtiquetaPrecio);
    }

    [Fact]
    public async Task Se_da_de_alta_un_producto_por_kg_con_stock_en_kg()
    {
        using var e = new EntornoPantallas();
        var p = Productos(e);
        p.VerAltaCommand.Execute(null);
        Assert.Contains("Embutidos", p.Categorias);
        p.Descripcion = "Salame milán";
        p.Categoria = "Embutidos";
        p.Proveedor = "Fiambres SA";
        p.UnidadElegida = Kg(p);
        p.CostoTexto = "8000";
        p.MargenTexto = "40";
        p.StockInicialTexto = "3,25";

        await p.CrearCommand.ExecuteAsync(null);

        Assert.Null(p.MensajeError);
        var salame = Assert.Single(e.Servicios.Comercio.BuscarProductos("Salame"));
        Assert.Equal(UnidadMedida.Kg, salame.UnidadMedida);
        Assert.Equal(3.25m, salame.Cantidad);
        Assert.Equal(11200m, salame.PrecioFinal);
        var fila = Assert.Single(p.Filas);
        Assert.Equal("$ 11.200,00 / kg", fila.PrecioVenta);
        Assert.Equal("3,25 kg", fila.CantidadDisponible);
        Assert.False(p.PorPeso); // el formulario quedó limpio, en «Unidad»
        Assert.Null(p.Categoria);

        // Los productos guardados quedan «por kg» al volver a abrir el programa.
        Assert.Equal(UnidadMedida.Kg, new Contenedor(e.Rutas).Comercio.BuscarProducto(salame.Codigo)!.UnidadMedida);
    }

    // ================= Panel de la venta =================

    [Fact]
    public async Task En_la_venta_por_kg_se_escriben_gramos_con_el_sufijo_gr()
    {
        using var e = new EntornoPantallas();
        e.CrearProducto("Queso cremoso", costo: 1500m, margen: 30m, stock: 5m, codigoBarras: "200", unidad: UnidadMedida.Kg);
        await e.AbrirCajaDe(e.CrearEmpleado());
        var venta = new NuevaVentaViewModel(e.Contexto);

        venta.Busqueda = "200";
        await venta.AgregarPorEnterCommand.ExecuteAsync(null);
        Assert.True(venta.PanelAbierto);
        Assert.Equal("gr", venta.SufijoCantidad);
        Assert.Equal("$ 1.950,00 / kg", venta.PanelPrecioTexto);
        Assert.Equal(string.Empty, venta.CantidadTexto);             // hay que escribir los gramos
        Assert.False(venta.ConfirmarProductoCommand.CanExecute(null)); // «Agregar a la venta» deshabilitado

        venta.CantidadTexto = "dD250";                                // las letras no entran
        Assert.Equal("250", venta.CantidadTexto);
        Assert.True(venta.ConfirmarProductoCommand.CanExecute(null));
        Assert.Equal("$ 487,50", venta.PanelTotalTexto);              // 250 gr × $ 1,95

        venta.ConfirmarProductoCommand.Execute(null);
        var linea = Assert.Single(venta.Lineas);
        Assert.Equal("250 gr", linea.CantidadTexto);
        Assert.Equal("$ 1.950,00 / kg", linea.PrecioTexto);
        Assert.Equal("$ 487,50", linea.SubtotalTexto);
        Assert.False(linea.PuedeSumarUno);
        Assert.Equal("$ 487,50", venta.SubtotalTexto);
        Assert.Equal("$ 487,50", venta.TotalTexto);
    }

    [Fact]
    public async Task En_la_venta_por_unidad_se_escriben_enteros_con_el_sufijo_u()
    {
        using var e = new EntornoPantallas();
        e.CrearProducto("Yerba 1 kg", costo: 1000m, margen: 50m, stock: 10, codigoBarras: "100");
        await e.AbrirCajaDe(e.CrearEmpleado());
        var venta = new NuevaVentaViewModel(e.Contexto);

        venta.Busqueda = "100";
        await venta.AgregarPorEnterCommand.ExecuteAsync(null);
        Assert.Equal("u", venta.SufijoCantidad);
        Assert.Equal("$ 1.500,00", venta.PanelPrecioTexto);
        Assert.Equal("1", venta.CantidadTexto);

        venta.CantidadTexto = "0";
        Assert.False(venta.ConfirmarProductoCommand.CanExecute(null)); // tiene que ser mayor a 0
        venta.CantidadTexto = "abc";
        Assert.Equal(string.Empty, venta.CantidadTexto);
        Assert.False(venta.ConfirmarProductoCommand.CanExecute(null));
        venta.CantidadTexto = "2,5";                                   // por unidad no hay decimales
        Assert.Equal("25", venta.CantidadTexto);
        venta.CantidadTexto = "3";
        Assert.Equal("$ 4.500,00", venta.PanelTotalTexto);             // 3 × $ 1.500

        venta.ConfirmarProductoCommand.Execute(null);
        var linea = Assert.Single(venta.Lineas);
        Assert.Equal("3 u", linea.CantidadTexto);
        Assert.True(linea.PuedeSumarUno);
        Assert.Equal("$ 4.500,00", venta.TotalTexto);
    }

    // ================= Listado =================

    [Fact]
    public void El_listado_va_en_orden_alfabetico_con_las_medidas_de_menor_a_mayor_y_se_filtra_por_categoria()
    {
        using var e = new EntornoPantallas();
        foreach (var nombre in new[] { "Coca Cola 3 Lts", "Coca Cola Retornable 1.5 Lts", "Coca Cola 500 Ml", "Coca Cola 1.5 Lts" })
            e.CrearProducto(nombre, categoria: "Bebidas");
        e.CrearProducto("Yerba 1 kg");
        var p = Productos(e);

        Assert.Equal(new[] { "Coca Cola 500 Ml", "Coca Cola 1.5 Lts", "Coca Cola 3 Lts", "Coca Cola Retornable 1.5 Lts", "Yerba 1 kg" },
            p.Filas.Select(f => f.Descripcion));
        Assert.Equal(ProductosViewModel.TodasLasCategorias, p.CategoriaFiltro);

        p.CategoriaFiltro = "Almacén";
        Assert.Equal("Yerba 1 kg", Assert.Single(p.Filas).Descripcion);
        p.CategoriaFiltro = ProductosViewModel.TodasLasCategorias;
        p.Busqueda = "retornable";
        Assert.Single(p.Filas);
    }

    // ================= Dar de baja =================

    [Fact]
    public async Task Para_dar_de_baja_se_busca_el_producto_y_se_confirma()
    {
        using var e = new EntornoPantallas();
        var yerba = e.CrearProducto("Yerba 1 kg", codigoBarras: "7790001");
        var p = Productos(e);

        p.VerBajaCommand.Execute(null);
        await p.DarDeBajaCommand.ExecuteAsync(null);
        Assert.Contains("Primero buscá", p.MensajeError);

        await EntornoPantallas.Elegir(p, "7790001", paraDarDeBaja: true);
        Assert.True(p.MostrarBaja);
        Assert.Equal("Yerba 1 kg", p.BajaDescripcion);
        Assert.Equal("7790001", p.BajaCodigoBarras);
        Assert.Equal("Proveedor SA", p.BajaProveedor);

        await p.DarDeBajaCommand.ExecuteAsync(null);
        Assert.Contains("Yerba 1 kg", Assert.Single(e.Dialogos.Preguntas));
        Assert.Null(e.Servicios.Comercio.BuscarProducto(yerba.Codigo));
        Assert.Contains("Se dio de baja", p.MensajeOk);
        Assert.False(p.HayElegido);
    }

    // ================= Restock =================

    [Fact]
    public void En_restock_un_producto_que_no_existe_lleva_a_dar_de_alta()
    {
        using var e = new EntornoPantallas();
        var p = Productos(e);
        p.VerRestockCommand.Execute(null);

        p.RestockCodigoBarras = "999";
        Assert.True(p.RestockNoRegistrado);
        Assert.Contains("Producto NO registrado", p.RestockMensaje);
        Assert.Contains("«Dar de Alta Producto»", p.RestockMensaje);

        p.RestockDescripcion = "Alfajor triple";
        p.IrAAltaCommand.Execute(null);
        Assert.True(p.EnAlta);
        Assert.Equal("Alfajor triple", p.Descripcion);
        Assert.Equal("999", p.CodigoBarras);
    }

    [Fact]
    public async Task En_restock_se_encuentra_el_producto_y_se_confirma_con_costo_y_vencimiento()
    {
        using var e = new EntornoPantallas();
        var coca = e.CrearProducto("Coca Cola 1.5 Lts", costo: 2000m, margen: 50m, stock: 4, codigoBarras: "7790895");
        e.CrearProducto("Coca Cola 3 Lts");
        var p = Productos(e);
        p.VerRestockCommand.Execute(null);

        // Por descripción: varias coincidencias, se elige de la lista.
        p.RestockDescripcion = "Coca";
        Assert.True(p.HayRestockSugerencias);
        Assert.Equal(2, p.RestockSugerencias.Count);
        p.RestockDescripcion = string.Empty;

        // Por código de barras: lo encuentra.
        p.RestockCodigoBarras = "7790895";
        Assert.True(p.RestockEncontrado);
        Assert.Contains("Producto encontrado: Coca Cola 1.5 Lts", p.RestockMensaje);
        Assert.Equal("2000", p.RestockCostoTexto);
        Assert.Equal("Cantidad (unidades)", p.EtiquetaRestockCantidad);

        p.RestockCantidadTexto = "12";
        p.RestockCostoTexto = "2200";
        Assert.Contains("$ 3.300,00", p.RestockPrecioNuevo); // mismo margen
        p.RestockFechaTexto = "31/03/27";
        await p.ConfirmarRestockCommand.ExecuteAsync(null);

        Assert.Null(p.MensajeError);
        Assert.Contains("Ingresaron 12 unidades", p.MensajeOk);
        var guardado = new Contenedor(e.Rutas).Comercio.BuscarProducto(coca.Codigo)!;
        Assert.Equal(16, guardado.Cantidad);
        Assert.Equal(2200m, guardado.PrecioCosto);
        Assert.Equal(new DateTime(2027, 3, 31), guardado.FechaVencimiento);
        Assert.False(p.RestockEncontrado); // quedó listo para el siguiente
    }

    // ================= Precios y promociones =================

    [Fact]
    public async Task Precios_y_promociones_aplica_y_quita_promociones()
    {
        using var e = new EntornoPantallas();
        var coca = e.CrearProducto("Coca Cola 1.5 Lts", costo: 2380m, margen: 50m, categoria: "Bebidas"); // $ 3.570
        e.CrearProducto("Galletitas Oreo", costo: 1000m, margen: 50m, categoria: "Golosinas");
        e.EntrarComo(e.Admin);
        var pantalla = new PreciosPromocionesViewModel(e.Contexto);
        Assert.False(pantalla.AplicarPromocionCommand.CanExecute(null)); // sin producto elegido

        pantalla.Seleccionado = pantalla.Filas.Single(f => f.Codigo == coca.Codigo);
        Assert.Equal("$ 3.570,00", pantalla.Seleccionado.Precio);
        Assert.Equal("0", pantalla.Seleccionado.Promo);
        pantalla.Descuento = 10m;
        await pantalla.AplicarPromocionCommand.ExecuteAsync(null);

        var fila = pantalla.Filas.Single(f => f.Codigo == coca.Codigo);
        Assert.Same(fila, pantalla.Seleccionado);    // sigue elegido
        Assert.Equal("10%", fila.Promo);
        Assert.Equal("$ 3.213,00", fila.PrecioFinal);
        Assert.Equal(3213m, e.Servicios.Comercio.BuscarProducto(coca.Codigo)!.PrecioConPromocion);

        await pantalla.QuitarTodasCommand.ExecuteAsync(null);
        Assert.Contains("1 producto", Assert.Single(e.Dialogos.Preguntas));
        Assert.Equal("$ 3.570,00", pantalla.Filas.Single(f => f.Codigo == coca.Codigo).PrecioFinal);
    }

    [Fact]
    public async Task Precios_y_promociones_ajusta_los_precios_de_una_categoria()
    {
        using var e = new EntornoPantallas();
        var coca = e.CrearProducto("Coca Cola 1.5 Lts", costo: 2000m, margen: 50m, categoria: "Bebidas"); // $ 3.000
        var oreo = e.CrearProducto("Galletitas Oreo", costo: 1000m, margen: 50m, categoria: "Golosinas");
        e.EntrarComo(e.Admin);
        var pantalla = new PreciosPromocionesViewModel(e.Contexto);

        await pantalla.AplicarAjusteCommand.ExecuteAsync(null);
        Assert.Contains("Elegí la categoría", pantalla.MensajeError);

        pantalla.Categoria = "Bebidas";
        pantalla.Ajuste = 10m;
        await pantalla.AplicarAjusteCommand.ExecuteAsync(null);

        Assert.Contains("subir un 10%", Assert.Single(e.Dialogos.Preguntas));
        Assert.Equal("$ 3.300,00", pantalla.Filas.Single(f => f.Codigo == coca.Codigo).Precio);
        Assert.Equal(1500m, e.Servicios.Comercio.BuscarProducto(oreo.Codigo)!.PrecioFinal);
        Assert.Equal(0m, pantalla.Ajuste);
        Assert.Equal(3300m, new Contenedor(e.Rutas).Comercio.BuscarProducto(coca.Codigo)!.PrecioFinal);
    }
}
