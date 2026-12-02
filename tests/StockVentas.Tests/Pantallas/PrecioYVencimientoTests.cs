namespace StockVentas.Tests.Pantallas;

/// <summary>Formulario de productos (precio final y días de aviso), panel de advertencias e historial de cajas.</summary>
public class PrecioYVencimientoTests
{
    private static ProductosViewModel Formulario(EntornoPantallas e)
    {
        e.EntrarComo(e.Admin);
        return new ProductosViewModel(e.Contexto)
        {
            Descripcion = "Leche entera 1 L", Categoria = "Lácteos", Proveedor = "La Serenísima", StockInicialTexto = "12"
        };
    }

    [Fact]
    public async Task Al_escribir_el_precio_final_se_calcula_el_margen_y_la_ganancia()
    {
        using var e = new EntornoPantallas();
        var pantalla = Formulario(e);

        pantalla.CostoTexto = "1100";
        pantalla.PrecioFinalTexto = "1.500";

        Assert.Equal("36,36", pantalla.MargenTexto);
        Assert.Contains("Ganancia por unidad: " + Formato.Moneda(400m), pantalla.TextoGanancia);
        Assert.False(pantalla.GananciaInvalida);

        await pantalla.CrearCommand.ExecuteAsync(null);

        var producto = Assert.Single(e.Servicios.Comercio.BuscarProductos(null));
        Assert.Equal(1500m, producto.PrecioFinal); // exactamente el precio que se escribió
        Assert.Equal(string.Empty, pantalla.PrecioFinalTexto);
        Assert.Equal(string.Empty, pantalla.TextoGanancia);
    }

    [Fact]
    public void Al_escribir_el_margen_se_calcula_el_precio_final_y_al_cambiar_el_costo_acompana()
    {
        using var e = new EntornoPantallas();
        var pantalla = Formulario(e);

        pantalla.MargenTexto = "40";
        Assert.Equal(string.Empty, pantalla.PrecioFinalTexto); // sin costo todavía no se puede calcular
        pantalla.CostoTexto = "1000";
        Assert.Equal("1400", pantalla.PrecioFinalTexto);

        pantalla.CostoTexto = "1.200,50";
        Assert.Equal("1680,7", pantalla.PrecioFinalTexto);

        // Si después se escribe el precio final, manda ese: el costo nuevo cambia el margen y no el precio.
        pantalla.PrecioFinalTexto = "2000";
        pantalla.CostoTexto = "1000";
        Assert.Equal("2000", pantalla.PrecioFinalTexto);
        Assert.Equal("100", pantalla.MargenTexto);
    }

    [Fact]
    public async Task Un_precio_final_que_no_supera_el_costo_se_explica()
    {
        using var e = new EntornoPantallas();
        var pantalla = Formulario(e);
        pantalla.CostoTexto = "1000";
        pantalla.PrecioFinalTexto = "900";

        Assert.True(pantalla.GananciaInvalida);
        Assert.Contains("mayor que el precio de costo", pantalla.TextoGanancia);

        await pantalla.CrearCommand.ExecuteAsync(null);
        Assert.Contains("mayor que el precio de costo", pantalla.MensajeError);
        Assert.Empty(e.Servicios.Comercio.BuscarProductos(null));
    }

    [Fact]
    public async Task Editar_sin_tocar_los_precios_conserva_el_precio_final_exacto()
    {
        using var e = new EntornoPantallas();
        var pantalla = Formulario(e);
        pantalla.CostoTexto = "1100";
        pantalla.PrecioFinalTexto = "1500";
        await pantalla.CrearCommand.ExecuteAsync(null);

        await EntornoPantallas.Elegir(pantalla, "Leche");
        Assert.Equal("36,36", pantalla.MargenTexto);
        Assert.Equal("1500", pantalla.PrecioFinalTexto);
        pantalla.Descripcion = "Leche descremada 1 L";
        await pantalla.ConfirmarModificacionCommand.ExecuteAsync(null);

        Assert.Equal(1500m, e.Servicios.Comercio.BuscarProductos(null).Single().PrecioFinal); // no quedó en 1499,96
    }

    [Fact]
    public async Task Los_dias_de_aviso_se_guardan_y_se_validan()
    {
        using var e = new EntornoPantallas();
        var pantalla = Formulario(e);
        Assert.Equal("7", pantalla.DiasAvisoTexto); // valor inicial
        pantalla.CostoTexto = "1000";
        pantalla.MargenTexto = "30";
        pantalla.FechaVencimientoTexto = Formato.Dia(DateTime.Today.AddDays(20));

        pantalla.DiasAvisoTexto = "una semana";
        await pantalla.CrearCommand.ExecuteAsync(null);
        Assert.Contains("días de anticipación", pantalla.MensajeError);

        pantalla.DiasAvisoTexto = "30";
        await pantalla.CrearCommand.ExecuteAsync(null);
        Assert.Null(pantalla.MensajeError);
        Assert.Equal("7", pantalla.DiasAvisoTexto); // el formulario vuelve al valor inicial

        var producto = new Contenedor(e.Rutas).Comercio.BuscarProductos(null).Single();
        Assert.Equal(30, producto.DiasAvisoVencimiento);
        var fila = pantalla.Filas.Single();
        Assert.True(fila.AvisoVencimiento); // vence en 20 días y avisa 30 antes
        Assert.Contains("aviso 30 días antes", fila.TextoVencimiento);
    }

    [Fact]
    public async Task Advertencias_muestra_productos_vencidos_por_vencer_y_quien_vendio_uno_vencido()
    {
        using var e = new EntornoPantallas();
        e.Servicios.Ejecutar(c => c.AnadirProducto(e.Admin, new DatosProducto("Leche entera 1 L", "Lácteos", "La Serenísima",
            1000m, 30m, "7790001", CantidadInicial: 10, FechaVencimiento: DateTime.Today.AddDays(-2))));
        e.Servicios.Ejecutar(c => c.AnadirProducto(e.Admin, new DatosProducto("Queso cremoso", "Lácteos", "La Serenísima",
            2000m, 30m, CantidadInicial: 5, FechaVencimiento: DateTime.Today.AddDays(3), DiasAvisoVencimiento: 5, UmbralPocoStock: 1)));
        var juan = e.CrearEmpleado();
        await e.AbrirCajaDe(juan);
        var venta = new NuevaVentaViewModel(e.Contexto) { Busqueda = "7790001", MontoRecibidoTexto = "5000" };
        await venta.AgregarPorEnterCommand.ExecuteAsync(null);
        venta.ConfirmarProductoCommand.Execute(null);
        await venta.ConfirmarCommand.ExecuteAsync(null);   // se permite vender el producto vencido
        Assert.Empty(e.Dialogos.Errores);

        e.EntrarComo(e.Admin);
        var shell = new ShellViewModel(e.Contexto);

        Assert.True(shell.HayGraves);
        Assert.Equal(3, shell.CantidadNuevas);
        Assert.All(shell.Advertencias, a => Assert.True(a.EsNueva));
        Assert.Contains("Productos vencidos: 1. Por vencer: 1. Ventas de productos vencidos: 1.", shell.ResumenVencimientos);

        var vencido = shell.Advertencias.Single(a => a.Titulo == "Producto vencido");
        Assert.StartsWith("Venció el ", vencido.Fecha);
        Assert.Contains("Leche entera 1 L", vencido.Detalle);
        Assert.Contains("quedan 9 unidades", vencido.Detalle);
        Assert.True(vencido.EsGrave);

        var porVencer = shell.Advertencias.Single(a => a.Titulo == "Producto por vencer");
        Assert.Contains("(en 3 días)", porVencer.Fecha);
        Assert.False(porVencer.EsGrave);

        var vendido = shell.Advertencias.Single(a => a.Tipo == TipoAdvertencia.VentaVencido);
        Assert.Equal("Vendió un producto vencido: Juan Pérez", vendido.Titulo);
        Assert.Contains("Juan Pérez vendió «Leche entera 1 L» × 1", vendido.Detalle);
    }

    [Fact]
    public void Sin_nada_que_avisar_el_boton_no_se_resalta()
    {
        using var e = new EntornoPantallas();
        e.CrearProducto();
        e.EntrarComo(e.Admin);
        var shell = new ShellViewModel(e.Contexto);
        Assert.False(shell.HayAdvertencias);
        Assert.False(shell.HayGraves);
        Assert.False(shell.HayNuevas);
        Assert.Equal(0, shell.CantidadNuevas);
        Assert.Equal("No hay advertencias nuevas.", shell.TextoNuevas);
    }
}

public class MarcarComoVistoTests
{
    [Fact]
    public async Task Marcar_como_visto_reinicia_el_numero_y_queda_guardado()
    {
        using var e = new EntornoPantallas();
        e.Servicios.Ejecutar(c => c.AnadirProducto(e.Admin, new DatosProducto("Leche entera 1 L", "Lácteos", "La Serenísima",
            1000m, 30m, CantidadInicial: 10, FechaVencimiento: DateTime.Today.AddDays(-1))));
        e.EntrarComo(e.Admin);
        var shell = new ShellViewModel(e.Contexto);
        Assert.Equal(1, shell.CantidadNuevas);
        Assert.True(shell.HayNuevas);
        Assert.Equal("Tenés 1 advertencia nueva.", shell.TextoNuevas);

        await shell.MarcarComoVistoCommand.ExecuteAsync(null);

        Assert.Equal(0, shell.CantidadNuevas);
        Assert.False(shell.HayNuevas);
        var aviso = Assert.Single(shell.Advertencias);      // el aviso sigue en la lista…
        Assert.False(aviso.EsNueva);                        // …pero ya no es nuevo
        Assert.Equal("No hay advertencias nuevas.", shell.TextoNuevas);

        // Al volver a abrir el programa sigue visto.
        var reabierto = new Contenedor(e.Rutas).Comercio;
        Assert.Equal(0, reabierto.ContarAdvertenciasNuevas(reabierto.BuscarEmpleado(e.Admin.Dni)));
    }
}
