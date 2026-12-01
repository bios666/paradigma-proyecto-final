namespace StockVentas.Tests.Pantallas;

/// <summary>Pantalla «Ventas» (pestañas y panel del producto), medios Débito y QR, y menú del empleado.</summary>
public class VentasYMediosTests
{
    // ================= Medios de pago =================

    [Fact]
    public async Task Debito_y_qr_aparecen_y_solo_credito_y_qr_tienen_recargo()
    {
        using var e = new EntornoPantallas();
        e.CrearProducto(stock: 20, codigoBarras: "111"); // $ 1.500
        e.Servicios.Ejecutar(c => c.CambiarRecargo(e.Admin, MedioPago.Tarjeta, 10m));
        e.Servicios.Ejecutar(c => c.CambiarRecargo(e.Admin, MedioPago.QR, 4m));
        var juan = e.CrearEmpleado();
        await e.AbrirCajaDe(juan);
        var venta = new NuevaVentaViewModel(e.Contexto);
        await EntornoPantallas.Agregar(venta, "111");

        Assert.Equal(new[] { "Efectivo", "Débito", "Tarjeta de crédito", "Transferencia", "QR", "Cuenta corriente" },
            venta.Medios.Select(m => m.Nombre));

        venta.Medio = venta.Medios.Single(m => m.Medio == MedioPago.Debito);
        Assert.False(venta.HayRecargo);
        Assert.Equal(Formato.Moneda(1500m), venta.TotalTexto);

        venta.Medio = venta.Medios.Single(m => m.Medio == MedioPago.Transferencia);
        Assert.False(venta.HayRecargo);

        venta.Medio = venta.Medios.Single(m => m.Medio == MedioPago.QR);
        Assert.True(venta.HayRecargo);
        Assert.Contains("por QR (4%)", venta.RecargoTexto);
        Assert.Equal(Formato.Moneda(1560m), venta.TotalTexto);

        venta.Medio = venta.Medios.Single(m => m.Medio == MedioPago.Tarjeta);
        Assert.Equal(Formato.Moneda(1650m), venta.TotalTexto);

        // Se vende con QR y la caja lo separa.
        venta.Medio = venta.Medios.Single(m => m.Medio == MedioPago.QR);
        await venta.ConfirmarCommand.ExecuteAsync(null);
        Assert.Contains("Recargo QR (4%)", Assert.Single(e.Dialogos.Tickets));
        await EntornoPantallas.Agregar(venta, "111", "2");
        venta.Medio = venta.Medios.Single(m => m.Medio == MedioPago.Debito);
        await venta.ConfirmarCommand.ExecuteAsync(null);

        var saldo = e.Servicios.Comercio.CajaAbiertaDe(juan.Dni)!.CalcularSaldo();
        Assert.Equal(1560m, saldo.VentasQR);
        Assert.Equal(3000m, saldo.VentasDebito);
        Assert.Equal(1560m + 3000m, saldo.TotalVendido);
        Assert.Equal(1000m, saldo.SaldoEfectivo); // ni débito ni QR entran como efectivo

        var caja = new CajaViewModel(e.Contexto);
        Assert.Contains(caja.Lineas, l => l.Etiqueta == "Ventas con QR" && l.Valor == Formato.Moneda(1560m));
        Assert.Contains(caja.Lineas, l => l.Etiqueta == "Ventas con débito" && l.Valor == Formato.Moneda(3000m));
    }

    [Fact]
    public async Task En_configuracion_se_cambian_los_recargos_de_credito_y_qr()
    {
        using var e = new EntornoPantallas();
        e.EntrarComo(e.Admin);
        var configuracion = new ConfiguracionViewModel(e.Contexto);
        Assert.Equal("0", configuracion.NuevoRecargoTexto);
        Assert.Equal("0", configuracion.NuevoRecargoQrTexto);

        configuracion.NuevoRecargoTexto = "12";
        configuracion.NuevoRecargoQrTexto = "5,5";
        await configuracion.GuardarRecargoCommand.ExecuteAsync(null);

        var comercio = new Contenedor(e.Rutas).Comercio;
        Assert.Equal(12m, comercio.PorcentajeRecargoTarjeta);
        Assert.Equal(5.5m, comercio.PorcentajeRecargoQR);
        Assert.Equal(0m, comercio.PorcentajeRecargo(MedioPago.Debito));
        Assert.Contains("QR 5,5%", configuracion.RecargoActual);
        Assert.Contains(e.Servicios.Comercio.ConsultarBitacora(e.Admin), b => b.Accion == "Recargo de qr modificado");
    }

    [Fact]
    public void Debito_y_transferencia_no_admiten_recargo()
    {
        using var e = new EntornoPantallas();
        var ex = Assert.Throws<ReglaNegocioException>(() => e.Servicios.Comercio.CambiarRecargo(e.Admin, MedioPago.Debito, 5m));
        Assert.Contains("Débito no tiene recargo", ex.Message);
        Assert.Throws<ReglaNegocioException>(() => e.Servicios.Comercio.CambiarRecargo(e.Admin, MedioPago.Transferencia, 5m));
    }

    // ================= Panel del producto =================

    [Fact]
    public async Task Al_elegir_una_coincidencia_se_abre_el_panel_y_al_aceptar_queda_en_la_lista()
    {
        using var e = new EntornoPantallas();
        e.CrearProducto("Yerba mate 1 kg", stock: 10);
        e.CrearProducto("Yerba mate 500 g", stock: 10);
        var juan = e.CrearEmpleado();
        await e.AbrirCajaDe(juan);
        var venta = new NuevaVentaViewModel(e.Contexto);

        venta.Busqueda = "yerba";
        Assert.True(venta.MostrarSugerencias);
        Assert.Equal(2, venta.Resultados.Count);

        // Con varias coincidencias, Enter pide elegir una.
        await venta.AgregarPorEnterCommand.ExecuteAsync(null);
        Assert.Contains("elegí uno de la lista", venta.MensajeError);
        Assert.False(venta.PanelAbierto);

        await venta.Resultados.Single(r => r.Descripcion == "Yerba mate 500 g").AgregarCommand.ExecuteAsync(null);
        Assert.True(venta.PanelAbierto);
        Assert.False(venta.MostrarSugerencias);       // el panel tapa las coincidencias
        Assert.Equal("1", venta.CantidadTexto);
        venta.CantidadTexto = "3";
        venta.ConfirmarProductoCommand.Execute(null);

        var linea = Assert.Single(venta.Lineas);
        Assert.Equal("Yerba mate 500 g", linea.Descripcion);
        Assert.Equal(3, linea.CantidadNumero);
        Assert.Equal(string.Empty, venta.Busqueda);   // la búsqueda queda lista para el próximo
        Assert.False(venta.MostrarSugerencias);
    }

    [Fact]
    public async Task Cancelar_el_panel_no_agrega_nada()
    {
        using var e = new EntornoPantallas();
        e.CrearProducto(stock: 10, codigoBarras: "111");
        var juan = e.CrearEmpleado();
        await e.AbrirCajaDe(juan);
        var venta = new NuevaVentaViewModel(e.Contexto) { Busqueda = "111" };

        await venta.AgregarPorEnterCommand.ExecuteAsync(null);
        venta.CantidadTexto = "4";
        venta.CerrarPanelCommand.Execute(null);

        Assert.False(venta.PanelAbierto);
        Assert.Empty(venta.Lineas);
    }

    // ================= Pestañas de «Ventas» =================

    [Fact]
    public async Task Ventas_tiene_registrar_historial_y_cancelar()
    {
        using var e = new EntornoPantallas();
        var producto = e.CrearProducto(stock: 10, codigoBarras: "111");
        var juan = e.CrearEmpleado();
        await e.AbrirCajaDe(juan);

        // Una venta de una caja anterior (ya cerrada) y otra de la caja abierta.
        var vieja = e.Servicios.Comercio.NuevaVenta(juan);
        vieja.AnadirProducto(producto, 1);
        e.Servicios.Ejecutar(c => c.ConfirmarVenta(juan, vieja, MedioPago.Debito));
        e.Servicios.Ejecutar(c => c.CerrarCaja(juan, 1000m));
        await e.AbrirCajaDe(juan);

        var ventas = new VentasPantallaViewModel(e.Contexto);
        Assert.True(ventas.EnRegistrar);
        var registrar = Assert.IsType<NuevaVentaViewModel>(ventas.Pestana);
        await EntornoPantallas.Agregar(registrar, "111");
        registrar.Medio = registrar.Medios.Single(m => m.Medio == MedioPago.QR);
        await registrar.ConfirmarCommand.ExecuteAsync(null);

        ventas.HistorialDeVentasCommand.Execute(null);
        Assert.True(ventas.EnHistorial);
        var historial = Assert.IsType<VentasViewModel>(ventas.Pestana);
        Assert.Equal(2, historial.Filas.Count);                 // todas las suyas
        Assert.All(historial.Filas, f => Assert.False(f.SePuedeCancelar)); // acá solo se miran

        ventas.CancelarVentaCommand.Execute(null);
        Assert.True(ventas.EnCancelar);
        var cancelar = Assert.IsType<VentasViewModel>(ventas.Pestana);
        var fila = Assert.Single(cancelar.Filas);               // solo la de la caja abierta
        Assert.True(fila.SePuedeCancelar);
        await fila.CancelarCommand.ExecuteAsync(null);
        await cancelar.ConfirmarCancelacionCommand.ExecuteAsync(null);
        Assert.Empty(cancelar.Filas);                           // ya no queda nada para cancelar

        // Volver a «Registrar Venta» conserva lo que se estaba armando.
        ventas.RegistrarVentaCommand.Execute(null);
        registrar = Assert.IsType<NuevaVentaViewModel>(ventas.Pestana);
        await EntornoPantallas.Agregar(registrar, "111", "2");
        ventas.HistorialDeVentasCommand.Execute(null);
        ventas.RegistrarVentaCommand.Execute(null);
        Assert.Equal(2, Assert.Single(((NuevaVentaViewModel)ventas.Pestana).Lineas).CantidadNumero);
    }

    // ================= Menú del empleado =================

    [Fact]
    public void El_empleado_ve_su_nombre_y_la_fecha_y_no_tiene_mi_cuenta()
    {
        using var e = new EntornoPantallas();
        var juan = e.CrearEmpleado();
        e.EntrarComo(juan);
        var shell = new ShellViewModel(e.Contexto);

        Assert.Equal("Juan Pérez", shell.NombreUsuario);
        Assert.Equal(Formato.Dia(DateTime.Now), shell.FechaHoy);
        Assert.IsType<CajaViewModel>(shell.Contenido);          // arranca en «Caja»
        Assert.DoesNotContain(shell.Menu, m => m.Titulo == "Mi cuenta"); // la contraseña se la cambia el administrador

        e.Contexto.IrAMenu!("Cuentas Corrientes");
        Assert.Equal("Cuentas Corrientes", Assert.IsType<ClientesViewModel>(shell.Contenido).Titulo);
    }
}
