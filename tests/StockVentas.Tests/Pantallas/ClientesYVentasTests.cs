namespace StockVentas.Tests.Pantallas;

/// <summary>Etapa 5c a nivel de pantalla: clientes, cuenta corriente, cobro de pagos y cancelación de ventas.</summary>
public class ClientesYVentasTests
{
    private static Venta Vender(EntornoPantallas e, Empleado empleado, Producto producto, int cantidad,
        MedioPago medio = MedioPago.Efectivo, int? dniCliente = null)
    {
        var carrito = e.Servicios.Comercio.NuevaVenta(empleado);
        carrito.AnadirProducto(producto, cantidad);
        return e.Servicios.Ejecutar(c => c.ConfirmarVenta(empleado, carrito, medio, dniCliente,
            medio == MedioPago.Efectivo ? 1_000_000m : null));
    }

    /// <summary>Los clientes (cuentas corrientes) los da de alta el administrador.</summary>
    private static Cliente CrearCliente(EntornoPantallas e, int dni = 20111222) =>
        e.Servicios.Ejecutar(c => c.AnadirCliente(e.Admin, "Ana", "López", dni));

    // ================= Clientes =================

    [Fact]
    public async Task El_administrador_agrega_un_cliente_y_se_valida_el_dni()
    {
        using var e = new EntornoPantallas();
        e.EntrarComo(e.Admin);
        var pantalla = new ClientesViewModel(e.Contexto);

        pantalla.NuevoNombre = "Ana"; pantalla.NuevoApellido = "López"; pantalla.NuevoDni = "veinte";
        await pantalla.CrearClienteCommand.ExecuteAsync(null);
        Assert.Contains("DNI", pantalla.MensajeError);
        Assert.Empty(pantalla.Filas);

        pantalla.NuevoDni = "20111222";
        await pantalla.CrearClienteCommand.ExecuteAsync(null);
        Assert.Null(pantalla.MensajeError);
        var fila = Assert.Single(pantalla.Filas);
        Assert.Equal("Ana López", fila.Nombre);
        Assert.True(pantalla.HayElegido); // queda abierta su cuenta
        Assert.Equal("Ningún cliente tiene deuda.", pantalla.ResumenDeudas);

        // Mismo DNI otra vez: lo explica un cuadro de error.
        pantalla.NuevoNombre = "Otra"; pantalla.NuevoApellido = "Persona"; pantalla.NuevoDni = "20111222";
        await pantalla.CrearClienteCommand.ExecuteAsync(null);
        Assert.Contains("Ya hay un cliente", Assert.Single(e.Dialogos.Errores));
    }

    [Fact]
    public async Task El_empleado_no_crea_clientes_solo_cambia_la_deuda()
    {
        using var e = new EntornoPantallas();
        var juan = e.CrearEmpleado();
        e.EntrarComo(juan);
        var pantalla = new ClientesViewModel(e.Contexto);
        Assert.False(pantalla.EsAdministrador); // la vista oculta «Nuevo cliente»

        pantalla.NuevoNombre = "Ana"; pantalla.NuevoApellido = "López"; pantalla.NuevoDni = "20111222";
        await pantalla.CrearClienteCommand.ExecuteAsync(null);
        Assert.Contains("solo la puede realizar el administrador", Assert.Single(e.Dialogos.Errores));
        Assert.Empty(e.Servicios.Comercio.BuscarClientes(null));
    }

    [Fact]
    public async Task Se_cobra_un_pago_parcial_y_entra_como_efectivo_en_la_caja()
    {
        using var e = new EntornoPantallas();
        var producto = e.CrearProducto(costo: 1000m, margen: 50m); // $ 1.500
        var juan = e.CrearEmpleado();
        await e.AbrirCajaDe(juan, "1000");
        var cliente = CrearCliente(e);
        Vender(e, juan, producto, 2, MedioPago.CuentaCorriente, cliente.Dni); // debe $ 3.000

        var pantalla = new ClientesViewModel(e.Contexto);
        Assert.Contains("Deuda total: " + Formato.Moneda(3000m), pantalla.ResumenDeudas);
        Assert.False(pantalla.EsAdministrador);

        await pantalla.Filas.Single().VerCommand.ExecuteAsync(null);
        Assert.Equal("Debe " + Formato.Moneda(3000m), pantalla.DeudaTexto);

        pantalla.MontoPagoTexto = "1.200";
        await pantalla.CobrarPagoCommand.ExecuteAsync(null);

        Assert.Equal("Debe " + Formato.Moneda(1800m), pantalla.DeudaTexto);
        Assert.Contains("Entró como efectivo", pantalla.MensajeOk);
        Assert.Contains("Ahora debe " + Formato.Moneda(1800m), pantalla.MensajeOk);
        Assert.Equal(2, pantalla.Movimientos.Count);
        Assert.Equal("− " + Formato.Moneda(1200m), pantalla.Movimientos[0].MontoTexto); // el más nuevo primero
        Assert.Equal(1200m, e.Servicios.Comercio.CajaAbiertaDe(juan.Dni)!.CalcularSaldo().PagosDeuda);

        // Quedó guardado.
        Assert.Equal(1800m, new Contenedor(e.Rutas).Comercio.BuscarCliente(cliente.Dni)!.Deuda);
    }

    [Fact]
    public async Task Un_pago_con_monto_invalido_o_mayor_a_la_deuda_se_explica()
    {
        using var e = new EntornoPantallas();
        var producto = e.CrearProducto();
        var juan = e.CrearEmpleado();
        await e.AbrirCajaDe(juan);
        var cliente = CrearCliente(e);
        Vender(e, juan, producto, 1, MedioPago.CuentaCorriente, cliente.Dni); // debe $ 1.500
        var pantalla = new ClientesViewModel(e.Contexto);
        await pantalla.Filas.Single().VerCommand.ExecuteAsync(null);

        pantalla.MontoPagoTexto = "abc";
        await pantalla.CobrarPagoCommand.ExecuteAsync(null);
        Assert.Contains("cuánto dinero entregó", pantalla.MensajeError);

        pantalla.MontoPagoTexto = "9000";
        await pantalla.CobrarPagoCommand.ExecuteAsync(null);
        Assert.Contains("supera la deuda", Assert.Single(e.Dialogos.Errores));
        Assert.Equal(1500m, e.Servicios.Comercio.BuscarCliente(cliente.Dni)!.Deuda);
    }

    [Fact]
    public async Task Sin_la_caja_abierta_no_se_puede_cobrar()
    {
        using var e = new EntornoPantallas();
        var producto = e.CrearProducto();
        var juan = e.CrearEmpleado();
        await e.AbrirCajaDe(juan);
        var cliente = CrearCliente(e);
        Vender(e, juan, producto, 1, MedioPago.CuentaCorriente, cliente.Dni);
        e.Servicios.Ejecutar(c => c.CerrarCaja(juan, 1000m));

        var pantalla = new ClientesViewModel(e.Contexto);
        await pantalla.Filas.Single().VerCommand.ExecuteAsync(null);
        pantalla.MontoPagoTexto = "500";
        await pantalla.CobrarPagoCommand.ExecuteAsync(null);

        Assert.Contains("abrir tu caja", Assert.Single(e.Dialogos.Errores));
        Assert.Equal(1500m, e.Servicios.Comercio.BuscarCliente(cliente.Dni)!.Deuda);
    }

    [Fact]
    public async Task El_administrador_carga_y_anula_compras()
    {
        using var e = new EntornoPantallas();
        var juan = e.CrearEmpleado();
        var cliente = CrearCliente(e);
        e.EntrarComo(e.Admin);

        var pantalla = new ClientesViewModel(e.Contexto);
        Assert.True(pantalla.EsAdministrador);

        await pantalla.Filas.Single().VerCommand.ExecuteAsync(null);
        pantalla.DescripcionCompra = "Mercadería del mes";
        pantalla.MontoCompraTexto = "8000";
        await pantalla.CargarCompraCommand.ExecuteAsync(null);
        Assert.Equal("Debe " + Formato.Moneda(8000m), pantalla.DeudaTexto);
        var movimiento = Assert.Single(pantalla.Movimientos);
        Assert.True(movimiento.SePuedeAnular);

        // Sin motivo no se anula.
        await movimiento.AnularCommand.ExecuteAsync(null);
        Assert.Contains("motivo", pantalla.MensajeError);
        Assert.Equal(8000m, e.Servicios.Comercio.BuscarCliente(cliente.Dni)!.Deuda);

        pantalla.MotivoAnulacion = "Se cargó por error";
        await pantalla.Movimientos.Single().AnularCommand.ExecuteAsync(null);
        Assert.Equal("No debe nada", pantalla.DeudaTexto);
        Assert.Contains("anulada", pantalla.Movimientos.Single().Descripcion);
        Assert.False(pantalla.Movimientos.Single().SePuedeAnular);
        Assert.Contains(e.Servicios.Comercio.ConsultarBitacora(e.Admin), b => b.Accion.Contains("anulada"));
    }

    [Fact]
    public async Task El_administrador_registra_una_entrega_de_dinero_sin_caja()
    {
        using var e = new EntornoPantallas();
        var cliente = CrearCliente(e);
        e.Servicios.Ejecutar(c => c.RegistrarCompraManual(e.Admin, cliente.Dni, 5000m, "Mercadería"));
        e.EntrarComo(e.Admin);
        var pantalla = new ClientesViewModel(e.Contexto);
        Assert.Equal("Registrar entrega", pantalla.TextoBotonPago);

        await pantalla.Filas.Single().VerCommand.ExecuteAsync(null);
        pantalla.MontoPagoTexto = "2.000";
        await pantalla.CobrarPagoCommand.ExecuteAsync(null);

        Assert.Equal("Debe " + Formato.Moneda(3000m), pantalla.DeudaTexto);
        Assert.Equal($"Se registró la entrega de {Formato.Moneda(2000m)}. Ahora debe {Formato.Moneda(3000m)}.", pantalla.MensajeOk);
        Assert.Contains("administrador", pantalla.Movimientos[0].Descripcion);
        Assert.Empty(e.Servicios.Comercio.Cajas); // el administrador no tiene caja: no entra en ninguna
        Assert.Contains(e.Servicios.Comercio.ConsultarBitacora(e.Admin), b => b.Accion == "Entrega de dinero en cuenta corriente");
        Assert.Equal(3000m, new Contenedor(e.Rutas).Comercio.BuscarCliente(cliente.Dni)!.Deuda); // quedó guardado
    }

    [Fact]
    public async Task No_se_da_de_baja_a_un_cliente_con_deuda_pero_si_sin_deuda()
    {
        using var e = new EntornoPantallas();
        var juan = e.CrearEmpleado();
        var cliente = CrearCliente(e);
        e.EntrarComo(e.Admin);
        var pantalla = new ClientesViewModel(e.Contexto);
        await pantalla.Filas.Single().VerCommand.ExecuteAsync(null);

        pantalla.DescripcionCompra = "Fiado"; pantalla.MontoCompraTexto = "500";
        await pantalla.CargarCompraCommand.ExecuteAsync(null);
        await pantalla.DarDeBajaCommand.ExecuteAsync(null);
        Assert.Contains("deuda", Assert.Single(e.Dialogos.Errores));
        Assert.Single(pantalla.Filas);

        e.Servicios.Ejecutar(c => c.AnularCompraManual(e.Admin,
            e.Servicios.Comercio.BuscarCliente(cliente.Dni)!.Movimientos.Single().Id, "error"));
        pantalla = new ClientesViewModel(e.Contexto);
        await pantalla.Filas.Single().VerCommand.ExecuteAsync(null);
        await pantalla.DarDeBajaCommand.ExecuteAsync(null);
        Assert.Empty(pantalla.Filas);
        Assert.False(pantalla.HayElegido);
    }

    // ================= Mis ventas =================

    [Fact]
    public async Task Una_devolucion_vuelve_el_stock_y_resta_de_la_caja()
    {
        using var e = new EntornoPantallas();
        var producto = e.CrearProducto(stock: 10);
        var juan = e.CrearEmpleado();
        await e.AbrirCajaDe(juan, "1000");
        var venta = Vender(e, juan, producto, 3);

        var pantalla = new VentasViewModel(e.Contexto);
        var fila = Assert.Single(pantalla.Filas);
        Assert.True(fila.SePuedeCancelar);
        Assert.Equal(7, e.Servicios.Comercio.BuscarProducto(producto.Codigo)!.Cantidad);

        await fila.CancelarCommand.ExecuteAsync(null);
        Assert.True(pantalla.Cancelando);
        Assert.Equal(MotivoCancelacion.Devolucion, pantalla.Motivo!.Motivo);
        await pantalla.ConfirmarCancelacionCommand.ExecuteAsync(null);

        Assert.False(pantalla.Cancelando);
        Assert.Contains("Devolución", pantalla.MensajeOk);
        Assert.Equal(10, e.Servicios.Comercio.BuscarProducto(producto.Codigo)!.Cantidad);
        Assert.Equal(1000m, e.Servicios.Comercio.CajaAbiertaDe(juan.Dni)!.CalcularSaldo().SaldoEfectivo);
        var filaNueva = Assert.Single(pantalla.Filas);
        Assert.Equal("Cancelada (Devolución)", filaNueva.Estado);
        Assert.False(filaNueva.SePuedeCancelar);
        Assert.True(e.Servicios.Comercio.BuscarVenta(venta.NumeroVenta)!.EstaCancelada);
    }

    [Fact]
    public async Task Un_fallido_no_devuelve_el_stock_y_queda_en_la_lista_de_fallidos()
    {
        using var e = new EntornoPantallas();
        var producto = e.CrearProducto(stock: 10);
        var juan = e.CrearEmpleado();
        await e.AbrirCajaDe(juan);
        Vender(e, juan, producto, 2);

        var pantalla = new VentasViewModel(e.Contexto);
        await pantalla.Filas.Single().CancelarCommand.ExecuteAsync(null);
        pantalla.Motivo = pantalla.Motivos.Single(m => m.Motivo == MotivoCancelacion.Fallido);
        pantalla.Nota = "Estaba roto";
        await pantalla.ConfirmarCancelacionCommand.ExecuteAsync(null);

        Assert.Equal(8, e.Servicios.Comercio.BuscarProducto(producto.Codigo)!.Cantidad);
        var fallido = Assert.Single(e.Servicios.Comercio.ListarFallidos(e.Admin));
        Assert.Equal(2, fallido.Cantidad);
    }

    [Fact]
    public async Task Si_la_persona_no_confirma_la_venta_no_se_cancela()
    {
        using var e = new EntornoPantallas();
        var producto = e.CrearProducto(stock: 10);
        var juan = e.CrearEmpleado();
        await e.AbrirCajaDe(juan);
        Vender(e, juan, producto, 1);

        var pantalla = new VentasViewModel(e.Contexto);
        await pantalla.Filas.Single().CancelarCommand.ExecuteAsync(null);
        e.Dialogos.Respuesta = false;
        await pantalla.ConfirmarCancelacionCommand.ExecuteAsync(null);

        Assert.Equal(9, e.Servicios.Comercio.BuscarProducto(producto.Codigo)!.Cantidad);
        Assert.DoesNotContain(e.Servicios.Comercio.Ventas, v => v.EstaCancelada);

        pantalla.NoCancelarCommand.Execute(null);
        Assert.False(pantalla.Cancelando);
    }

    [Fact]
    public async Task Cancelar_una_venta_a_cuenta_corriente_baja_la_deuda_del_cliente()
    {
        using var e = new EntornoPantallas();
        var producto = e.CrearProducto();
        var juan = e.CrearEmpleado();
        await e.AbrirCajaDe(juan);
        var cliente = CrearCliente(e);
        Vender(e, juan, producto, 2, MedioPago.CuentaCorriente, cliente.Dni); // $ 3.000

        var pantalla = new VentasViewModel(e.Contexto);
        await pantalla.Filas.Single().CancelarCommand.ExecuteAsync(null);
        await pantalla.ConfirmarCancelacionCommand.ExecuteAsync(null);

        Assert.Equal(0m, e.Servicios.Comercio.BuscarCliente(cliente.Dni)!.Deuda);
    }

    [Fact]
    public async Task Las_ventas_de_una_caja_cerrada_se_ven_pero_no_se_cancelan()
    {
        using var e = new EntornoPantallas();
        var producto = e.CrearProducto();
        var juan = e.CrearEmpleado();
        await e.AbrirCajaDe(juan);
        Vender(e, juan, producto, 1);
        e.Servicios.Ejecutar(c => c.CerrarCaja(juan, 2500m));

        var pantalla = new VentasViewModel(e.Contexto);
        var fila = Assert.Single(pantalla.Filas);
        Assert.False(fila.SePuedeCancelar);
        Assert.Empty(new VentasViewModel(e.Contexto, ModoVentas.Cancelar).Filas); // no aparece para cancelar

        await fila.VerTicketCommand.ExecuteAsync(null);
        Assert.Contains("TOTAL", Assert.Single(e.Dialogos.Tickets));
    }

    [Fact]
    public async Task Cada_empleado_ve_solo_sus_ventas()
    {
        using var e = new EntornoPantallas();
        var producto = e.CrearProducto(stock: 20);
        var juan = e.CrearEmpleado();
        var maria = e.CrearEmpleado(dni: 28999888, usuario: "maria");
        await e.AbrirCajaDe(juan);
        await e.AbrirCajaDe(maria);
        Vender(e, juan, producto, 1);
        Vender(e, maria, producto, 2);

        e.EntrarComo(maria);
        var pantalla = new VentasViewModel(e.Contexto);
        var fila = Assert.Single(pantalla.Filas);
        Assert.Contains("2 unidades", fila.Detalle);
    }
}
