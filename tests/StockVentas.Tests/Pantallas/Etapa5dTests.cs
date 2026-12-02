namespace StockVentas.Tests.Pantallas;

/// <summary>Etapa 5d: historial, reportes, configuración (recargo y copias), edición de productos y empleados, y corrección de cajas.</summary>
public class Etapa5dTests
{
    private static Venta Vender(EntornoPantallas e, Empleado empleado, Producto producto, int cantidad,
        MedioPago medio = MedioPago.Efectivo)
    {
        var carrito = e.Servicios.Comercio.NuevaVenta(empleado);
        carrito.AnadirProducto(e.Servicios.Comercio.BuscarProducto(producto.Codigo)!, cantidad);
        return e.Servicios.Ejecutar(c => c.ConfirmarVenta(empleado, carrito, medio, null,
            medio == MedioPago.Efectivo ? 1_000_000m : null));
    }

    private static (MainWindowViewModel Principal, ShellViewModel Shell) Entrar(EntornoPantallas e, Empleado usuario)
    {
        var principal = new MainWindowViewModel(e.Contexto);
        principal.IniciarSesion(usuario);
        return (principal, (ShellViewModel)principal.Actual!);
    }

    // ================= Historial =================

    [Fact]
    public async Task El_historial_filtra_por_vendedor_estado_y_fecha_y_muestra_el_ticket()
    {
        using var e = new EntornoPantallas();
        var producto = e.CrearProducto(stock: 50);
        var juan = e.CrearEmpleado();
        var maria = e.CrearEmpleado(dni: 28999888, usuario: "maria");
        await e.AbrirCajaDe(juan);
        await e.AbrirCajaDe(maria);
        Vender(e, juan, producto, 1);
        var cancelada = Vender(e, juan, producto, 2);
        Vender(e, maria, producto, 3);
        e.Servicios.Ejecutar(c => c.CancelarVenta(juan, cancelada.NumeroVenta, MotivoCancelacion.Devolucion));
        e.EntrarComo(e.Admin);

        var historial = new HistorialViewModel(e.Contexto);
        Assert.Equal(3, historial.Filas.Count);
        Assert.Contains("1 cancelada(s)", historial.Resumen);
        Assert.Contains("Total de las vigentes: " + Formato.Moneda(1500m * 4), historial.Resumen);
        Assert.Contains(historial.Vendedores, v => v.Nombre == "Administrador");

        historial.Vendedor = historial.Vendedores.Single(v => v.Dni == maria.Dni);
        historial.BuscarCommand.Execute(null);
        var deMaria = Assert.Single(historial.Filas);   // solo la venta de ella
        Assert.Contains("3 unidades", deMaria.Detalle);
        Assert.StartsWith("Juan Pérez · ", deMaria.Detalle); // el ayudante de pruebas le pone ese nombre a todos

        historial.TodoCommand.Execute(null);
        historial.Estado = historial.Estados.Single(x => x.Canceladas == true);
        historial.BuscarCommand.Execute(null);
        var fila = Assert.Single(historial.Filas);
        Assert.Equal("Cancelada (Devolución)", fila.Estado);

        await fila.VerTicketCommand.ExecuteAsync(null);
        Assert.Contains("TOTAL", Assert.Single(e.Dialogos.Tickets));

        // Período: mañana no hay ventas; una fecha mal escrita se explica.
        historial.TodoCommand.Execute(null);
        historial.DesdeTexto = Formato.Dia(DateTime.Now.AddDays(1));
        historial.BuscarCommand.Execute(null);
        Assert.Empty(historial.Filas);
        historial.DesdeTexto = "ayer";
        historial.BuscarCommand.Execute(null);
        Assert.Contains("Desde", historial.MensajeError);

        historial.HoyCommand.Execute(null);
        Assert.Null(historial.MensajeError);
        Assert.Equal(3, historial.Filas.Count);
    }

    // ================= Reportes =================

    [Fact]
    public async Task El_reporte_calcula_la_ganancia_y_lista_fallidos_y_operaciones()
    {
        using var e = new EntornoPantallas();
        var producto = e.CrearProducto(costo: 1000m, margen: 50m, stock: 20); // precio $ 1.500
        var juan = e.CrearEmpleado();
        await e.AbrirCajaDe(juan);
        Vender(e, juan, producto, 2);                    // vigente: vende 3000, cuesta 2000
        var vencida = Vender(e, juan, producto, 1);      // vencido: resta su costo (1000)
        var fallida = Vender(e, juan, producto, 1);      // fallido: no cuenta como venta ni resta costo
        e.Servicios.Ejecutar(c => c.CancelarVenta(juan, vencida.NumeroVenta, MotivoCancelacion.Vencido));
        e.Servicios.Ejecutar(c => c.CancelarVenta(juan, fallida.NumeroVenta, MotivoCancelacion.Fallido));
        e.EntrarComo(e.Admin);

        var reportes = new ReportesViewModel(e.Contexto); // arranca con «este mes»
        Assert.Equal(Formato.Moneda(3000m), reportes.Ganancias[0].Valor);
        Assert.Equal("− " + Formato.Moneda(2000m), reportes.Ganancias[1].Valor);
        Assert.Equal("− " + Formato.Moneda(1000m), reportes.Ganancias[2].Valor);
        Assert.Equal("Ganancia: " + Formato.Moneda(0m), reportes.TextoGanancia);
        Assert.Equal("Yerba 1 kg × 1", Assert.Single(reportes.Fallidos).Titulo);
        Assert.Contains(reportes.Bitacora, b => b.Accion == "Venta cancelada");

        reportes.MesAnteriorCommand.Execute(null);
        Assert.Equal("Ganancia: " + Formato.Moneda(0m), reportes.TextoGanancia);
        Assert.Equal(Formato.Moneda(0m), reportes.Ganancias[0].Valor);
        Assert.Empty(reportes.Fallidos);

        reportes.DesdeTexto = "31/12/2026";
        reportes.HastaTexto = "01/12/2026";
        reportes.CalcularCommand.Execute(null);
        Assert.Contains("posterior", reportes.MensajeError);
    }

    // ================= Configuración =================

    [Fact]
    public async Task El_recargo_de_tarjeta_se_cambia_y_se_aplica_en_la_venta()
    {
        using var e = new EntornoPantallas();
        e.CrearProducto(stock: 10, codigoBarras: "7790001");
        var juan = e.CrearEmpleado();
        e.EntrarComo(e.Admin);
        var configuracion = new ConfiguracionViewModel(e.Contexto);

        configuracion.NuevoRecargoTexto = "diez";
        await configuracion.GuardarRecargoCommand.ExecuteAsync(null);
        Assert.Contains("porcentaje", configuracion.MensajeError);

        configuracion.NuevoRecargoTexto = "10%";
        await configuracion.GuardarRecargoCommand.ExecuteAsync(null);
        Assert.Contains("10%", configuracion.RecargoActual);
        Assert.Equal(10m, new Contenedor(e.Rutas).Comercio.PorcentajeRecargoTarjeta);

        await e.AbrirCajaDe(juan);
        var venta = new NuevaVentaViewModel(e.Contexto) { Busqueda = "7790001" };
        await venta.AgregarPorEnterCommand.ExecuteAsync(null);
        venta.ConfirmarProductoCommand.Execute(null);
        venta.Medio = venta.Medios.Single(m => m.Medio == MedioPago.Tarjeta);
        Assert.Equal(Formato.Moneda(1650m), venta.TotalTexto);
    }

    [Fact]
    public async Task Se_hace_una_copia_y_al_restaurarla_se_vuelve_a_ese_momento()
    {
        using var e = new EntornoPantallas();
        e.CrearProducto("Yerba 1 kg");
        var (principal, _) = Entrar(e, e.Admin);
        var configuracion = new ConfiguracionViewModel(e.Contexto);

        await configuracion.HacerCopiaCommand.ExecuteAsync(null);
        Assert.Contains("Se hizo la copia", configuracion.MensajeOk);
        var copia = Assert.Single(configuracion.Copias);
        Assert.StartsWith("Copia hecha a mano", copia.Titulo);

        e.CrearProducto("Azúcar 1 kg"); // después de la copia

        e.Dialogos.Respuesta = false; // primero dice que no
        await copia.RestaurarCommand.ExecuteAsync(null);
        Assert.Equal(2, e.Servicios.Comercio.BuscarProductos(null).Count);

        e.Dialogos.Respuesta = true;
        await copia.RestaurarCommand.ExecuteAsync(null);

        Assert.Empty(e.Dialogos.Errores);
        Assert.Equal("Yerba 1 kg", Assert.Single(e.Servicios.Comercio.BuscarProductos(null)).Descripcion);
        Assert.IsType<ShellViewModel>(principal.Actual);           // sigue con la sesión, con los datos restaurados
        Assert.True(e.Sesion.EsAdministrador);
        Assert.Contains(e.Servicios.Comercio.ConsultarBitacora(e.Admin), b => b.Accion == "Copia de seguridad restaurada");
        Assert.Contains(e.Servicios.Respaldos.Listar(), c => c.Nombre.Contains("antes-de-restaurar")); // se puede volver atrás
        Assert.Single(new Contenedor(e.Rutas).Comercio.BuscarProductos(null)); // quedó guardado
    }

    [Theory]
    [InlineData("20261121-183000-automatico.zip", "Copia automática del día")]
    [InlineData("20261121-183000-turno-juan.zip", "Copia hecha a mano (juan)")]
    [InlineData("20261121-183000-antes-de-cerrar-caja.zip", "Antes de cerrar caja")]
    [InlineData("20261121-183000-antes-de-cancelar-venta-12.zip", "Antes de cancelar la venta N° 12")]
    [InlineData("20261121-183000-antes-de-cerrar-caja-1.zip", "Antes de cerrar caja 1")]
    public void Las_copias_se_describen_en_palabras(string archivo, string esperado) =>
        Assert.Equal(esperado, FilaCopia.DescribirMotivo(archivo));

    // ================= Editar productos =================

    [Fact]
    public async Task Al_modificar_un_producto_cambian_sus_datos_pero_no_el_stock()
    {
        using var e = new EntornoPantallas();
        var producto = e.CrearProducto("Yerba 1 kg", costo: 1000m, margen: 50m, stock: 10, codigoBarras: "7790001");
        e.CrearProducto("Azúcar 1 kg", codigoBarras: "7790002");
        e.EntrarComo(e.Admin);
        var pantalla = new ProductosViewModel(e.Contexto);

        // «Modificar Producto»: sin elegir, no hay formulario; se ve la lista de productos disponibles.
        pantalla.VerModificarCommand.Execute(null);
        Assert.True(pantalla.MostrarListaElegir);
        Assert.Equal(2, pantalla.Sugerencias.Count);
        Assert.False(pantalla.MostrarFormulario);
        await EntornoPantallas.Elegir(pantalla, "7790001");
        Assert.True(pantalla.HayElegido);
        Assert.True(pantalla.MostrarFormulario);
        Assert.Equal("Yerba 1 kg", pantalla.Descripcion);
        Assert.Equal("1000", pantalla.CostoTexto);

        // Un código de barras de otro producto: se explica y sigue modificando.
        pantalla.CodigoBarras = "7790002";
        await pantalla.ConfirmarModificacionCommand.ExecuteAsync(null);
        Assert.Contains("código de barras", Assert.Single(e.Dialogos.Errores));
        Assert.True(pantalla.HayElegido);

        pantalla.CodigoBarras = "7790001";
        pantalla.Descripcion = "Yerba mate 1 kg";
        pantalla.CostoTexto = "1.200";
        pantalla.FechaVencimientoTexto = "30/06/27";
        await pantalla.ConfirmarModificacionCommand.ExecuteAsync(null);

        Assert.False(pantalla.HayElegido);
        Assert.Contains("Yerba mate 1 kg", pantalla.MensajeOk);
        var guardado = new Contenedor(e.Rutas).Comercio.BuscarProducto(producto.Codigo)!;
        Assert.Equal("Yerba mate 1 kg", guardado.Descripcion);
        Assert.Equal(1800m, guardado.PrecioFinal);
        Assert.Equal(10, guardado.Cantidad); // el stock no se tocó
        Assert.Equal(new DateTime(2027, 6, 30), guardado.FechaVencimiento);

        // Cambiar de pestaña deja el formulario vacío.
        await EntornoPantallas.Elegir(pantalla, "Azúcar");
        pantalla.VerAltaCommand.Execute(null);
        Assert.False(pantalla.HayElegido);
        Assert.Equal(string.Empty, pantalla.Descripcion);
    }

    // ================= Editar empleados =================

    [Fact]
    public async Task Al_editar_un_empleado_cambian_sus_datos_y_puede_entrar_con_la_contrasena_nueva()
    {
        using var e = new EntornoPantallas();
        var juan = e.CrearEmpleado();
        e.CrearEmpleado(dni: 28999888, usuario: "maria");
        e.EntrarComo(e.Admin);
        var pantalla = new EmpleadosViewModel(e.Contexto);

        await pantalla.Filas.Single(f => f.Dni == juan.Dni).EditarCommand.ExecuteAsync(null);
        Assert.True(pantalla.Editando);
        Assert.Equal("juan", pantalla.EditarUsuario);

        // Usuario repetido: no cambia nada (ni siquiera el nombre).
        pantalla.EditarNombre = "Juan Carlos";
        pantalla.EditarUsuario = "MARIA";
        await pantalla.GuardarCambiosCommand.ExecuteAsync(null);
        Assert.Contains("ya está en uso", Assert.Single(e.Dialogos.Errores));
        Assert.Equal("Juan", e.Servicios.Comercio.BuscarEmpleado(juan.Dni)!.Nombre);

        pantalla.EditarUsuario = "juanca";
        pantalla.EditarContrasena = "nueva456";
        await pantalla.GuardarCambiosCommand.ExecuteAsync(null);

        Assert.False(pantalla.Editando);
        Assert.Contains("«juanca»", pantalla.MensajeOk);
        var fila = pantalla.Filas.Single(f => f.Dni == juan.Dni);
        Assert.Equal("Juan Carlos Pérez", fila.Nombre);
        Assert.Contains("Usuario: juanca", fila.Detalle);

        var reabierto = new Contenedor(e.Rutas).Comercio;
        Assert.Equal(juan.Dni, reabierto.IniciarSesion("juanca", "nueva456").Dni);
        Assert.Throws<ReglaNegocioException>(() => reabierto.IniciarSesion("juanca", "clave123"));
    }

    [Fact]
    public void Una_contrasena_nueva_invalida_no_deja_al_empleado_a_medio_modificar()
    {
        using var e = new EntornoPantallas();
        var juan = e.CrearEmpleado();
        var cambios = new CambiosEmpleado("Otro", "Nombre", "otro", ContrasenaNueva: "123");

        Assert.Throws<ReglaNegocioException>(() => e.Servicios.Comercio.ModificarEmpleado(e.Admin, juan.Dni, cambios));

        var actual = e.Servicios.Comercio.BuscarEmpleado(juan.Dni)!;
        Assert.Equal("Juan", actual.Nombre);
        Assert.Equal("juan", actual.Usuario);
    }

    // ================= Corregir cajas cerradas =================

    [Fact]
    public async Task El_administrador_corrige_una_caja_cerrada_y_queda_registrado()
    {
        using var e = new EntornoPantallas();
        var juan = e.CrearEmpleado();
        await e.AbrirCajaDe(juan, "1000");
        e.Servicios.Ejecutar(c => c.CerrarCaja(juan, 900m)); // faltan 100
        e.EntrarComo(e.Admin);

        var cajas = new CajasViewModel(e.Contexto);
        var cerrada = Assert.Single(cajas.Cerradas);
        Assert.Contains("Faltan " + Formato.Moneda(100m), cerrada.Montos);
        Assert.True(cerrada.HayDiferencia);

        await cerrada.CorregirCommand.ExecuteAsync(null);
        Assert.True(cajas.Corrigiendo);
        Assert.Equal("900", cajas.CorregirContadoTexto);

        cajas.CorregirContadoTexto = "1000";
        await cajas.GuardarCorreccionCommand.ExecuteAsync(null);
        Assert.Contains("motivo", cajas.ErrorCorreccion);

        cajas.MotivoCorreccion = "Se contó mal: había un billete de 100 en el cajón";
        await cajas.GuardarCorreccionCommand.ExecuteAsync(null);

        Assert.False(cajas.Corrigiendo);
        Assert.Contains("no hay diferencia", cajas.MensajeOk);
        var detalle = $"Efectivo contado: antes {Formato.Moneda(900m)} → ahora {Formato.Moneda(1000m)}";
        Assert.Contains(detalle, cajas.MensajeOk);           // qué monto se corrigió y cómo quedó
        var corregida = Assert.Single(cajas.Cerradas);
        Assert.Contains("Sin diferencia", corregida.Montos);
        Assert.Contains(detalle, corregida.Correccion);
        Assert.DoesNotContain("Monto inicial", corregida.Correccion); // el inicial no cambió
        Assert.Contains("Motivo: Se contó mal", corregida.Correccion);
        Assert.Contains(e.Servicios.Comercio.ConsultarBitacora(e.Admin),
            b => b.Accion == "Caja modificada" && b.Detalle.Contains("billete de 100"));
        Assert.Equal(0m, new Contenedor(e.Rutas).Comercio.BuscarCaja(cerrada.Numero)!.Diferencia);
    }

    // ================= Inicio =================

    [Fact]
    public async Task El_inicio_del_administrador_cuenta_las_cajas_abiertas_de_los_empleados()
    {
        using var e = new EntornoPantallas();
        var juan = e.CrearEmpleado();
        e.EntrarComo(e.Admin);
        Assert.Contains("Cajas de empleados abiertas ahora: 0", new InicioViewModel(e.Contexto).ResumenCajas);

        await e.AbrirCajaDe(juan, "500");
        e.EntrarComo(e.Admin);
        Assert.Contains("Cajas de empleados abiertas ahora: 1", new InicioViewModel(e.Contexto).ResumenCajas);
    }
}
