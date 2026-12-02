namespace StockVentas.Tests.Pantallas;

/// <summary>
/// Pruebas de la Etapa 5b a nivel de pantalla: se manejan los ViewModels (lo que hace cada botón)
/// sobre archivos reales, con diálogos falsos. No dibujan ventanas.
/// </summary>
public class PantallasTests
{
    // ================= Caja del empleado =================

    [Fact]
    public async Task El_empleado_abre_su_caja_y_ve_su_saldo()
    {
        using var e = new EntornoPantallas();
        var juan = e.CrearEmpleado();
        e.EntrarComo(juan);

        var caja = new CajaViewModel(e.Contexto);
        Assert.False(caja.TieneCaja);

        caja.MontoInicialTexto = "1.000,50";
        await caja.AbrirCommand.ExecuteAsync(null);

        Assert.True(caja.TieneCaja);
        Assert.StartsWith($"Caja {juan.NombreCompleto} abierta el ", caja.Titulo);
        Assert.Contains(caja.Lineas, l => l.Etiqueta == "Monto inicial" && l.Valor == Formato.Moneda(1000.50m));
        Assert.NotNull(e.Servicios.Comercio.CajaAbiertaDe(juan.Dni));
    }

    [Fact]
    public async Task Un_monto_inicial_mal_escrito_se_explica_y_no_abre_la_caja()
    {
        using var e = new EntornoPantallas();
        var juan = e.CrearEmpleado();
        e.EntrarComo(juan);

        var caja = new CajaViewModel(e.Contexto) { MontoInicialTexto = "mil pesos" };
        await caja.AbrirCommand.ExecuteAsync(null);

        Assert.False(caja.TieneCaja);
        Assert.Contains("monto inicial", caja.MensajeError);
        Assert.Null(e.Servicios.Comercio.CajaAbiertaDe(juan.Dni));
    }

    [Fact]
    public async Task Cerrar_la_caja_informa_si_sobra_o_falta_efectivo()
    {
        using var e = new EntornoPantallas();
        var juan = e.CrearEmpleado();
        await e.AbrirCajaDe(juan, "1000");
        var caja = new CajaViewModel(e.Contexto) { EfectivoContadoTexto = "900" };

        await caja.CerrarCommand.ExecuteAsync(null);

        Assert.False(caja.TieneCaja);
        Assert.Contains("Faltan", caja.ResultadoCierre);
        Assert.Contains(Formato.Moneda(100m), caja.ResultadoCierre);
        Assert.Contains("$ 1.000,00", e.Dialogos.Preguntas.Single()); // mostró lo esperado antes de cerrar
    }

    [Fact]
    public async Task Si_la_persona_no_confirma_el_cierre_la_caja_sigue_abierta()
    {
        using var e = new EntornoPantallas();
        var juan = e.CrearEmpleado();
        await e.AbrirCajaDe(juan);
        e.Dialogos.Respuesta = false;

        var caja = new CajaViewModel(e.Contexto) { EfectivoContadoTexto = "1000" };
        await caja.CerrarCommand.ExecuteAsync(null);

        Assert.NotNull(e.Servicios.Comercio.CajaAbiertaDe(juan.Dni));
    }

    // ================= Nueva venta =================

    [Fact]
    public async Task Sin_caja_abierta_la_pantalla_de_venta_lo_avisa()
    {
        using var e = new EntornoPantallas();
        e.EntrarComo(e.CrearEmpleado());

        var venta = new NuevaVentaViewModel(e.Contexto);

        Assert.False(venta.HayCaja);
        await Task.CompletedTask;
    }

    [Fact]
    public async Task Una_venta_completa_con_lector_de_codigo_de_barras_efectivo_y_ticket()
    {
        using var e = new EntornoPantallas();
        var producto = e.CrearProducto(stock: 10, codigoBarras: "7790001");
        var juan = e.CrearEmpleado();
        await e.AbrirCajaDe(juan);

        var venta = new NuevaVentaViewModel(e.Contexto);
        Assert.True(venta.HayCaja);

        venta.Busqueda = "yerba";
        Assert.Single(venta.Resultados);

        // El lector escribe el código y aprieta Enter: se abre el panel del producto.
        venta.Busqueda = "7790001";
        await venta.AgregarPorEnterCommand.ExecuteAsync(null);
        Assert.True(venta.PanelAbierto);
        Assert.Equal("Yerba 1 kg", venta.PanelDescripcion);
        Assert.Equal(Formato.Moneda(1500m), venta.PanelPrecioTexto);
        venta.CantidadTexto = "2";
        Assert.Equal(Formato.Moneda(3000m), venta.PanelTotalTexto); // precio por cantidad
        venta.ConfirmarProductoCommand.Execute(null);
        Assert.False(venta.PanelAbierto);

        Assert.Single(venta.Lineas);
        Assert.Equal(string.Empty, venta.Busqueda);
        Assert.Equal(Formato.Moneda(3000m), venta.TotalTexto);
        Assert.True(venta.HayLineas);

        venta.MontoRecibidoTexto = "5.000";
        Assert.Equal("Vuelto: " + Formato.Moneda(2000m), venta.VueltoTexto);

        await venta.ConfirmarCommand.ExecuteAsync(null);

        var ticket = Assert.Single(e.Dialogos.Tickets);
        Assert.Contains("TOTAL", ticket);
        Assert.DoesNotContain("Atendió", ticket);
        Assert.Empty(venta.Lineas);
        Assert.Empty(e.Dialogos.Errores);
        Assert.Equal(8, e.Servicios.Comercio.BuscarProducto(producto.Codigo)!.Cantidad);

        // Quedó guardado en el archivo: otra "apertura del programa" ve la venta.
        var reabierto = new Contenedor(e.Rutas);
        var guardada = Assert.Single(reabierto.Comercio.Ventas);
        Assert.Equal(3000m, guardada.Total);
        Assert.Equal(2000m, guardada.Vuelto);
    }

    [Fact]
    public async Task No_se_puede_agregar_mas_que_el_stock_y_se_explica_cuanto_queda()
    {
        using var e = new EntornoPantallas();
        e.CrearProducto(stock: 2, codigoBarras: "111");
        var juan = e.CrearEmpleado();
        await e.AbrirCajaDe(juan);
        var venta = new NuevaVentaViewModel(e.Contexto);

        await EntornoPantallas.Agregar(venta, "111", "3");

        Assert.Empty(venta.Lineas);
        Assert.True(venta.PanelAbierto);              // el panel sigue abierto para corregir la cantidad
        Assert.Contains("Quedan 2", venta.PanelError);
    }

    [Fact]
    public async Task Las_cantidades_invalidas_y_el_efectivo_insuficiente_se_explican_sin_romper_nada()
    {
        using var e = new EntornoPantallas();
        e.CrearProducto(stock: 10, codigoBarras: "111");
        var juan = e.CrearEmpleado();
        await e.AbrirCajaDe(juan);
        var venta = new NuevaVentaViewModel(e.Contexto);

        await EntornoPantallas.Agregar(venta, "111", "dos");
        Assert.Contains("cantidad válida", venta.PanelError);

        venta.CantidadTexto = "1";
        venta.ConfirmarProductoCommand.Execute(null);

        venta.MontoRecibidoTexto = "100";
        Assert.StartsWith("Faltan", venta.VueltoTexto);
        await venta.ConfirmarCommand.ExecuteAsync(null);
        Assert.Contains("no alcanza", Assert.Single(e.Dialogos.Errores));
        Assert.Single(venta.Lineas);          // el carrito sigue intacto
        Assert.Empty(e.Dialogos.Tickets);
    }

    [Fact]
    public async Task El_recargo_de_tarjeta_se_muestra_antes_de_confirmar()
    {
        using var e = new EntornoPantallas();
        e.Servicios.Ejecutar(c => c.CambiarRecargoTarjeta(e.Admin, 10m));
        e.CrearProducto(stock: 10, codigoBarras: "111");
        var juan = e.CrearEmpleado();
        await e.AbrirCajaDe(juan);
        var venta = new NuevaVentaViewModel(e.Contexto);

        await EntornoPantallas.Agregar(venta, "111"); // $1500
        venta.Medio = venta.Medios.Single(m => m.Medio == MedioPago.Tarjeta);

        Assert.True(venta.HayRecargo);
        Assert.Contains(Formato.Moneda(150m), venta.RecargoTexto);
        Assert.Equal(Formato.Moneda(1650m), venta.TotalTexto);
        Assert.False(venta.EsEfectivo);

        await venta.ConfirmarCommand.ExecuteAsync(null);
        Assert.Contains("Recargo crédito", Assert.Single(e.Dialogos.Tickets));
    }

    [Fact]
    public async Task Venta_a_cuenta_corriente_sin_comprobante_de_pago()
    {
        using var e = new EntornoPantallas();
        e.CrearProducto(stock: 10, codigoBarras: "111");
        e.Servicios.Ejecutar(c => c.AnadirCliente(e.Admin, "María", "López", 25111222)); // lo da de alta el administrador
        var juan = e.CrearEmpleado();
        await e.AbrirCajaDe(juan);
        var venta = new NuevaVentaViewModel(e.Contexto);

        await EntornoPantallas.Agregar(venta, "111");
        venta.Medio = venta.Medios.Single(m => m.Medio == MedioPago.CuentaCorriente);
        Assert.True(venta.EsCuentaCorriente);

        // Sin elegir cliente no deja confirmar.
        await venta.ConfirmarCommand.ExecuteAsync(null);
        Assert.Contains("elegir un cliente", venta.MensajeError);

        venta.BusquedaCliente = "López";
        venta.ClienteElegido = Assert.Single(venta.Clientes);
        Assert.Contains("López", venta.TextoCliente);

        await venta.ConfirmarCommand.ExecuteAsync(null);

        Assert.Equal(1500m, e.Servicios.Comercio.BuscarCliente(25111222)!.Deuda);
        Assert.Empty(e.Dialogos.Tickets); // en cuenta corriente no se genera comprobante de pago
        Assert.Contains("cuenta corriente de María López", venta.MensajeOk);
        Assert.Contains("No se genera comprobante", venta.MensajeOk);

        // En «Mis ventas» tampoco aparece «Ver ticket» para esa venta.
        var misVentas = new VentasViewModel(e.Contexto);
        Assert.False(Assert.Single(misVentas.Filas).TieneTicket);
    }

    [Fact]
    public async Task El_carrito_se_conserva_al_cambiar_de_pantalla_y_bloquea_el_cierre_de_caja()
    {
        using var e = new EntornoPantallas();
        e.CrearProducto(stock: 10, codigoBarras: "111");
        var juan = e.CrearEmpleado();
        await e.AbrirCajaDe(juan);

        var venta = new NuevaVentaViewModel(e.Contexto);
        await EntornoPantallas.Agregar(venta, "111");

        // Se va a otra pantalla y vuelve: el carrito sigue.
        Assert.Single(new NuevaVentaViewModel(e.Contexto).Lineas);

        // Regla de la Etapa 3: no se cierra la caja con una venta sin confirmar.
        var caja = new CajaViewModel(e.Contexto) { EfectivoContadoTexto = "1000" };
        await caja.CerrarCommand.ExecuteAsync(null);
        Assert.Contains("productos en la venta", Assert.Single(e.Dialogos.Errores));
        Assert.NotNull(e.Servicios.Comercio.CajaAbiertaDe(juan.Dni));

        // Vaciando la venta, ya se puede cerrar.
        await venta.VaciarCommand.ExecuteAsync(null);
        await caja.CerrarCommand.ExecuteAsync(null);
        Assert.Null(e.Servicios.Comercio.CajaAbiertaDe(juan.Dni));
    }

    [Fact]
    public async Task Sumar_y_quitar_lineas_del_carrito()
    {
        using var e = new EntornoPantallas();
        e.CrearProducto(stock: 3, codigoBarras: "111");
        var juan = e.CrearEmpleado();
        await e.AbrirCajaDe(juan);
        var venta = new NuevaVentaViewModel(e.Contexto);

        await EntornoPantallas.Agregar(venta, "111");
        await venta.Lineas[0].MasCommand.ExecuteAsync(null);
        Assert.Equal("2 u", venta.Lineas[0].CantidadTexto);

        await venta.Lineas[0].MasCommand.ExecuteAsync(null);
        await venta.Lineas[0].MasCommand.ExecuteAsync(null); // supera el stock de 3
        Assert.Equal("3 u", venta.Lineas[0].CantidadTexto);
        Assert.Single(e.Dialogos.Errores);

        await venta.Lineas[0].QuitarCommand.ExecuteAsync(null);
        Assert.Empty(venta.Lineas);
        Assert.False(venta.HayLineas);
    }

    [Fact]
    public async Task Si_falla_el_guardado_la_venta_no_se_registra_el_carrito_se_conserva_y_se_puede_reintentar()
    {
        if (OperatingSystem.IsWindows()) return; // se simula un disco sin permiso de escritura (Linux)

        using var e = new EntornoPantallas();
        var producto = e.CrearProducto(stock: 10, codigoBarras: "111");
        var juan = e.CrearEmpleado();
        await e.AbrirCajaDe(juan);
        var venta = new NuevaVentaViewModel(e.Contexto);
        await EntornoPantallas.Agregar(venta, "111");
        venta.MontoRecibidoTexto = "5000";

        var carpeta = e.Rutas.CarpetaDatos;
        File.SetUnixFileMode(carpeta, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        try
        {
            await venta.ConfirmarCommand.ExecuteAsync(null);
        }
        finally
        {
            File.SetUnixFileMode(carpeta, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        Assert.Single(e.Dialogos.Errores);                       // se le avisó a la persona
        Assert.Empty(e.Dialogos.Tickets);                         // no hubo ticket
        Assert.Empty(e.Servicios.Comercio.Ventas);                // la venta no quedó registrada
        Assert.Equal(10, e.Servicios.Comercio.BuscarProducto(producto.Codigo)!.Cantidad); // el stock no bajó
        Assert.Single(venta.Lineas);                              // el carrito se conservó

        await venta.ConfirmarCommand.ExecuteAsync(null);          // reintento con el disco bien

        Assert.Single(e.Dialogos.Tickets);
        Assert.Single(e.Servicios.Comercio.Ventas);
        Assert.Equal(9, e.Servicios.Comercio.BuscarProducto(producto.Codigo)!.Cantidad);
    }

    // ================= Administrador =================

    [Fact]
    public async Task La_pantalla_Cajas_del_administrador_es_solo_el_historial_de_cajas()
    {
        using var e = new EntornoPantallas();
        var juan = e.CrearEmpleado(30111222, "juan");
        var pedro = e.CrearEmpleado(30111333, "pedro");
        e.EntrarComo(e.Admin);
        Assert.False(new CajasViewModel(e.Contexto).HayCerradas);

        await e.AbrirCajaDe(juan, "1000");
        e.Servicios.Ejecutar(c => c.CerrarCaja(juan, 1000m));
        await e.AbrirCajaDe(pedro, "500"); // la de Pedro sigue abierta: todavía no está en el historial
        e.EntrarComo(e.Admin);

        var cajas = new CajasViewModel(e.Contexto);
        Assert.True(cajas.HayCerradas);
        Assert.Contains(juan.NombreCompleto, Assert.Single(cajas.Cerradas).Fechas);
    }

    [Fact]
    public async Task El_administrador_crea_empleados_y_productos_desde_las_pantallas()
    {
        using var e = new EntornoPantallas();
        e.EntrarComo(e.Admin);

        var empleados = new EmpleadosViewModel(e.Contexto)
        {
            Nombre = "Juan", Apellido = "Pérez", Dni = "30.111.222", Usuario = "juan", Contrasena = "clave123"
        };
        await empleados.CrearCommand.ExecuteAsync(null);
        Assert.Single(empleados.Filas);
        Assert.NotNull(e.Servicios.Comercio.IniciarSesion("juan", "clave123"));

        var productos = new ProductosViewModel(e.Contexto)
        {
            Descripcion = "Yerba 1 kg", Marca = "Taragüí", Categoria = "Almacén", Proveedor = "Prov", CostoTexto = "1.000",
            MargenTexto = "50", StockInicialTexto = "5"
        };
        await productos.CrearCommand.ExecuteAsync(null);
        var creado = Assert.Single(productos.Filas);
        Assert.Contains("Taragüí", creado.Descripcion);
        Assert.Equal("Taragüí", e.Servicios.Comercio.BuscarProducto(creado.Codigo)!.Marca);
        Assert.Equal(1500m, e.Servicios.Comercio.BuscarProducto(creado.Codigo)!.PrecioFinal);

        productos.VerRestockCommand.Execute(null);
        productos.RestockDescripcion = "Yerba 1 kg";
        Assert.True(productos.RestockEncontrado);
        productos.RestockCantidadTexto = "7";
        await productos.ConfirmarRestockCommand.ExecuteAsync(null);
        Assert.Equal(12, e.Servicios.Comercio.BuscarProducto(creado.Codigo)!.Cantidad);
    }

    [Fact]
    public async Task Los_datos_mal_escritos_en_los_formularios_se_explican()
    {
        using var e = new EntornoPantallas();
        e.EntrarComo(e.Admin);

        var empleados = new EmpleadosViewModel(e.Contexto) { Dni = "abc" };
        await empleados.CrearCommand.ExecuteAsync(null);
        Assert.Contains("DNI", empleados.MensajeError);

        var productos = new ProductosViewModel(e.Contexto) { CostoTexto = "caro" };
        await productos.CrearCommand.ExecuteAsync(null);
        Assert.Contains("precio de costo", productos.MensajeError);
        Assert.Empty(productos.Filas);
    }

    // ================= Menú =================

    [Fact]
    public async Task El_menu_depende_del_rol_y_se_puede_navegar_de_una_pantalla_a_otra()
    {
        using var e = new EntornoPantallas();
        var juan = e.CrearEmpleado();

        e.EntrarComo(juan);
        var empleado = new ShellViewModel(e.Contexto);
        Assert.Equal(new[] { "Caja", "Ventas", "Cuentas Corrientes", "Salidas" }, empleado.Menu.Select(m => m.Titulo));
        Assert.False(empleado.EsAdministrador);

        e.Contexto.IrAMenu!("Caja");
        Assert.IsType<CajaViewModel>(empleado.Contenido);

        e.EntrarComo(e.Admin);
        var admin = new ShellViewModel(e.Contexto);
        Assert.Equal(new[] { "Inicio", "Cajas", "Historial", "Reportes", "Clientes", "Empleados", "Productos", "Precios y promociones", "Configuración", "Mi cuenta" }, admin.Menu.Select(m => m.Titulo));
        Assert.True(admin.EsAdministrador);
        await Task.CompletedTask;
    }
}
