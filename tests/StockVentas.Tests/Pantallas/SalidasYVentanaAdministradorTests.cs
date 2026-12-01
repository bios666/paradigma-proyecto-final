namespace StockVentas.Tests.Pantallas;

/// <summary>
/// «Salidas» del empleado (con su caja), las salidas en el historial de cajas del administrador, y la segunda ventana
/// del administrador que se abre desde la sesión del empleado.
/// </summary>
public class SalidasYVentanaAdministradorTests
{
    // ================= Salidas =================

    [Fact]
    public async Task El_empleado_registra_una_salida_y_el_administrador_la_ve_en_la_caja_cerrada()
    {
        using var e = new EntornoPantallas();
        var juan = e.CrearEmpleado();
        e.EntrarComo(juan);
        Assert.False(new SalidasViewModel(e.Contexto).HayCaja); // sin caja no hay salidas

        await e.AbrirCajaDe(juan, "5000");
        var salidas = new SalidasViewModel(e.Contexto);
        Assert.True(salidas.HayCaja);
        Assert.Contains("$ 5.000,00", salidas.EfectivoTexto);

        // Se piden monto y motivo.
        salidas.MontoTexto = "dos mil";
        await salidas.RegistrarCommand.ExecuteAsync(null);
        Assert.Contains("monto", salidas.MensajeError);
        salidas.MontoTexto = "2.000";
        await salidas.RegistrarCommand.ExecuteAsync(null);
        Assert.Contains("motivo", salidas.MensajeError);

        salidas.Motivo = "Pago al proveedor de pan";
        await salidas.RegistrarCommand.ExecuteAsync(null);
        Assert.Null(salidas.MensajeError);
        Assert.Contains("$ 2.000,00", Assert.Single(e.Dialogos.Preguntas)); // se confirma antes
        var fila = Assert.Single(salidas.Salidas);
        Assert.Equal("Pago al proveedor de pan", fila.Motivo);
        Assert.Equal("$ 2.000,00", fila.Monto);
        Assert.Contains("$ 3.000,00", salidas.EfectivoTexto);
        Assert.Equal(string.Empty, salidas.MontoTexto);

        // En «Caja» se ve la línea y el efectivo esperado ya la descuenta.
        var caja = new CajaViewModel(e.Contexto);
        Assert.Contains(caja.Lineas, l => l.Etiqueta == "Salidas de dinero" && l.Valor == "− $ 2.000,00");
        Assert.Contains(caja.Lineas, l => l.Etiqueta == "Efectivo que debería haber" && l.Valor == "$ 3.000,00");
        caja.EfectivoContadoTexto = "3000";
        await caja.CerrarCommand.ExecuteAsync(null);
        Assert.Contains("no hay diferencia", caja.ResultadoCierre);

        // El administrador la ve en el historial de cajas (también después de volver a abrir el programa).
        e.EntrarComo(e.Admin);
        var cerrada = Assert.Single(new CajasViewModel(e.Contexto).Cerradas);
        Assert.True(cerrada.HaySalidas);
        Assert.Equal("Pago al proveedor de pan", Assert.Single(cerrada.Salidas).Motivo);
        Assert.Contains("Salidas $ 2.000,00", cerrada.Montos);
        var guardada = Assert.Single(new Contenedor(e.Rutas).Comercio.Cajas);
        Assert.Equal(2000m, Assert.Single(guardada.Salidas).Monto);
    }

    [Fact]
    public async Task No_se_puede_sacar_mas_efectivo_del_que_hay()
    {
        using var e = new EntornoPantallas();
        var juan = e.CrearEmpleado();
        await e.AbrirCajaDe(juan, "500");
        var salidas = new SalidasViewModel(e.Contexto) { MontoTexto = "800", Motivo = "Pago" };

        await salidas.RegistrarCommand.ExecuteAsync(null);

        Assert.Contains("no se puede retirar", Assert.Single(e.Dialogos.Errores));
        Assert.Empty(salidas.Salidas);
    }

    // ================= Segunda ventana del administrador =================

    [Fact]
    public async Task El_boton_Administrador_del_empleado_abre_la_otra_ventana()
    {
        using var e = new EntornoPantallas();
        var juan = e.CrearEmpleado();
        var abrio = 0;
        e.Contexto.AbrirAdministracion = () => abrio++;
        e.EntrarComo(juan);
        var shell = new ShellViewModel(e.Contexto);

        shell.AbrirAdministracionCommand.Execute(null);

        Assert.Equal(1, abrio);
        Assert.Equal(juan.Dni, e.Sesion.Usuario!.Dni); // la sesión del empleado sigue abierta
        await Task.CompletedTask;
    }

    [Fact]
    public async Task La_ventana_del_administrador_tiene_su_propia_sesion_y_se_cierra_al_salir()
    {
        using var e = new EntornoPantallas();
        var juan = e.CrearEmpleado();
        await e.AbrirCajaDe(juan, "1000"); // el empleado trabaja en la ventana principal

        var contexto = new ContextoApp(e.Servicios, e.Dialogos, new Sesion(e.Servicios)) { EsVentanaAdministracion = true };
        var cerrada = 0;
        var ventana = new MainWindowViewModel(contexto, soloAdministracion: true) { CerrarVentana = () => cerrada++ };

        // Empieza pidiendo la contraseña del administrador; «Atrás» cierra la ventana.
        ventana.Iniciar();
        var ingreso = Assert.IsType<IngresoAdministradorViewModel>(ventana.Actual);
        ingreso.AtrasCommand.Execute(null);
        Assert.Equal(1, cerrada);

        ventana.Iniciar();
        ingreso = Assert.IsType<IngresoAdministradorViewModel>(ventana.Actual);
        ingreso.Contrasena = "admin123";
        ingreso.EntrarCommand.Execute(null);
        var shell = Assert.IsType<ShellViewModel>(ventana.Actual);
        Assert.True(shell.EsAdministrador);
        Assert.True(ventana.PuedeSalir);

        // Cada ventana tiene su sesión: el empleado sigue con la suya.
        Assert.Equal(juan.Dni, e.Sesion.Usuario!.Dni);
        Assert.True(contexto.Sesion.EsAdministrador);

        // Cerrar la sesión del administrador cierra su ventana (no vuelve al inicio de sesión general).
        await shell.CerrarSesionCommand.ExecuteAsync(null);
        Assert.Equal(2, cerrada);
        Assert.Null(contexto.Sesion.Usuario);
        Assert.Equal(juan.Dni, e.Sesion.Usuario!.Dni);
    }

    [Fact]
    public async Task Desde_la_ventana_del_administrador_no_se_restauran_copias()
    {
        using var e = new EntornoPantallas();
        e.CrearProducto("Yerba 1 kg");
        var contexto = new ContextoApp(e.Servicios, e.Dialogos, new Sesion(e.Servicios)) { EsVentanaAdministracion = true };
        contexto.Sesion.Iniciar(e.Admin);
        var configuracion = new ConfiguracionViewModel(contexto);
        await configuracion.HacerCopiaCommand.ExecuteAsync(null);
        e.CrearProducto("Azúcar 1 kg");

        await Assert.Single(configuracion.Copias).RestaurarCommand.ExecuteAsync(null);

        Assert.Contains("no se puede restaurar", Assert.Single(e.Dialogos.Errores));
        Assert.Equal(2, e.Servicios.Comercio.BuscarProductos(null).Count); // no se restauró
    }
}
