using System.Text.Json.Nodes;
using StockVentas.Infrastructure.Almacenamiento;

namespace StockVentas.Tests.Pantallas;

/// <summary>
/// Pedidos posteriores a la 5c: no se cierra la sesión con la caja abierta, el administrador no vende ni tiene caja,
/// solo se venden productos existentes y con stock, y los productos tienen fecha de vencimiento.
/// </summary>
public class CajaSesionVentaAdminTests
{
    private static (MainWindowViewModel Principal, ShellViewModel Shell) Entrar(EntornoPantallas e, Empleado usuario)
    {
        var principal = new MainWindowViewModel(e.Contexto);
        principal.IniciarSesion(usuario);
        return (principal, (ShellViewModel)principal.Actual!);
    }

    // ================= Cerrar la caja antes de cerrar la sesión =================

    [Fact]
    public async Task El_empleado_no_puede_cerrar_la_sesion_con_la_caja_abierta()
    {
        using var e = new EntornoPantallas();
        var juan = e.CrearEmpleado();
        await e.AbrirCajaDe(juan, "1000");
        var (principal, shell) = Entrar(e, juan);
        Assert.False(principal.PuedeSalir); // tampoco puede cerrar la ventana

        await shell.CerrarSesionCommand.ExecuteAsync(null);

        Assert.Contains("Tenés la caja abierta", Assert.Single(e.Dialogos.Errores));
        Assert.Empty(e.Dialogos.Preguntas);              // ni siquiera pregunta: es un error
        Assert.Same(shell, principal.Actual);            // sigue con la sesión iniciada
        Assert.IsType<CajaViewModel>(shell.Contenido);   // y lo lleva a su caja
        Assert.Equal(juan.Dni, e.Sesion.Usuario!.Dni);

        // Cierra la caja y ahora sí puede salir.
        var caja = (CajaViewModel)shell.Contenido!;
        caja.EfectivoContadoTexto = "1000";
        await caja.CerrarCommand.ExecuteAsync(null);
        Assert.True(principal.PuedeSalir);

        await shell.CerrarSesionCommand.ExecuteAsync(null);
        Assert.IsType<InicioSesionViewModel>(principal.Actual);
        Assert.Null(e.Sesion.Usuario);
    }

    [Fact]
    public async Task Sin_caja_abierta_la_sesion_se_cierra_como_siempre()
    {
        using var e = new EntornoPantallas();
        var juan = e.CrearEmpleado();
        var (principal, shell) = Entrar(e, juan);
        Assert.True(principal.PuedeSalir);

        await shell.CerrarSesionCommand.ExecuteAsync(null);

        Assert.Empty(e.Dialogos.Errores);
        Assert.IsType<InicioSesionViewModel>(principal.Actual);
    }

    [Fact]
    public async Task La_caja_abierta_se_titula_con_el_nombre_del_empleado_la_fecha_y_la_hora()
    {
        using var e = new EntornoPantallas();
        var juan = e.CrearEmpleado();
        await e.AbrirCajaDe(juan, "1000");

        var caja = new CajaViewModel(e.Contexto);
        var apertura = e.Servicios.Comercio.CajaAbiertaDe(juan.Dni)!.FechaApertura;
        Assert.Equal($"Caja {juan.NombreCompleto} abierta el {apertura:dd/MM/yyyy} - {apertura:HH:mm}", caja.Titulo);

        caja.EfectivoContadoTexto = "1000";
        await caja.CerrarCommand.ExecuteAsync(null);
        Assert.Equal("Caja cerrada. El efectivo coincide: no hay diferencia.", caja.ResultadoCierre);
    }

    // ================= El administrador no vende ni tiene caja =================

    [Fact]
    public async Task El_menu_del_administrador_no_tiene_ventas_ni_caja_propia()
    {
        using var e = new EntornoPantallas();
        var (principal, shell) = Entrar(e, e.Admin);

        Assert.DoesNotContain(shell.Menu, m => m.Titulo is "Ventas" or "Mi caja" or "Caja");
        Assert.True(principal.PuedeSalir);

        await shell.CerrarSesionCommand.ExecuteAsync(null);
        Assert.Empty(e.Dialogos.Errores);
        Assert.IsType<InicioSesionViewModel>(principal.Actual);
    }

    [Fact]
    public async Task Si_en_datos_viejos_el_administrador_tenia_la_caja_abierta_se_cierra_sola_al_abrir_el_programa()
    {
        using var e = new EntornoPantallas();
        var juan = e.CrearEmpleado();
        await e.AbrirCajaDe(juan, "500");

        // Se simula el archivo de una versión anterior, en la que el administrador tenía su caja.
        var archivo = Path.Combine(e.Rutas.CarpetaDatos, RepositorioJson.NombreArchivo);
        var datos = JsonNode.Parse(File.ReadAllText(archivo))!;
        var cajaVieja = datos["Cajas"]![0]!;
        cajaVieja["DniEmpleado"] = e.Admin.Dni;
        cajaVieja["DniAbrio"] = e.Admin.Dni;
        File.WriteAllText(archivo, datos.ToJsonString());

        var comercio = new Contenedor(e.Rutas).Comercio;
        var cerrada = Assert.Single(comercio.Cajas);
        Assert.False(cerrada.EstaAbierta);
        Assert.Equal(500m, cerrada.EfectivoContado);
        Assert.Equal(0m, cerrada.Diferencia);
        Assert.Single(comercio.ConsultarBitacora(e.Admin), b => b.Accion == "Caja del administrador cerrada");

        // Quedó guardado: al volver a abrir el programa no se cierra ni se anota otra vez.
        var otraVez = new Contenedor(e.Rutas).Comercio;
        Assert.False(Assert.Single(otraVez.Cajas).EstaAbierta);
        Assert.Single(otraVez.ConsultarBitacora(e.Admin), b => b.Accion == "Caja del administrador cerrada");
    }

    // ================= Solo productos existentes y con stock =================

    [Fact]
    public async Task Los_productos_sin_stock_se_ven_pero_no_se_pueden_agregar()
    {
        using var e = new EntornoPantallas();
        e.CrearProducto("Yerba 1 kg", stock: 3);
        var azucar = e.CrearProducto("Azúcar 1 kg", stock: 0, codigoBarras: "7790002");
        await e.AbrirCajaDe(e.CrearEmpleado(), "0");

        var venta = new NuevaVentaViewModel(e.Contexto);
        Assert.Empty(venta.Resultados);          // sin escribir nada no se listan productos
        venta.Busqueda = "kg";                    // las coincidencias aparecen debajo de la lupa
        Assert.True(venta.MostrarSugerencias);
        var sinStock = venta.Resultados.Single(r => r.Codigo == azucar.Codigo);
        var conStock = venta.Resultados.Single(r => r.Codigo != azucar.Codigo);
        Assert.False(sinStock.HayStock);
        Assert.False(sinStock.AgregarCommand.CanExecute(null)); // el botón «Agregar» queda desactivado
        Assert.Contains("Sin stock", sinStock.StockTexto);
        Assert.True(conStock.AgregarCommand.CanExecute(null));

        // Ni con el lector de código de barras: el panel avisa que no hay stock y no lo agrega.
        await EntornoPantallas.Agregar(venta, "7790002");
        Assert.Empty(venta.Lineas);
        Assert.Contains("stock", venta.PanelError);
        venta.CerrarPanelCommand.Execute(null);

        // No se puede inventar un producto: lo que no existe no se encuentra.
        venta.Busqueda = "Producto inventado";
        await venta.AgregarPorEnterCommand.ExecuteAsync(null);
        Assert.Empty(venta.Lineas);
        Assert.Contains("No se encontró", venta.MensajeError);
    }

    // ================= Fecha de vencimiento =================

    [Fact]
    public async Task El_producto_guarda_su_fecha_de_vencimiento()
    {
        using var e = new EntornoPantallas();
        e.EntrarComo(e.Admin);
        var pantalla = new ProductosViewModel(e.Contexto)
        {
            Descripcion = "Leche entera 1 L", Categoria = "Lácteos", Proveedor = "La Serenísima",
            CostoTexto = "1000", MargenTexto = "30", StockInicialTexto = "12", FechaVencimientoTexto = "31/02/2026"
        };

        await pantalla.CrearCommand.ExecuteAsync(null);
        Assert.Contains("día/mes/año", pantalla.MensajeError);   // el 31 de febrero no existe
        Assert.Empty(e.Servicios.Comercio.BuscarProductos(null));

        pantalla.FechaVencimientoTexto = "15/12/26";
        await pantalla.CrearCommand.ExecuteAsync(null);
        Assert.Null(pantalla.MensajeError);
        Assert.Equal(string.Empty, pantalla.FechaVencimientoTexto); // el formulario queda limpio
        Assert.StartsWith("Vence 15/12/2026", Assert.Single(pantalla.Filas).TextoVencimiento);

        var guardado = Assert.Single(new Contenedor(e.Rutas).Comercio.BuscarProductos(null));
        Assert.Equal(new DateTime(2026, 12, 15), guardado.FechaVencimiento);
    }

    [Fact]
    public async Task La_fecha_de_vencimiento_es_opcional()
    {
        using var e = new EntornoPantallas();
        e.EntrarComo(e.Admin);
        var pantalla = new ProductosViewModel(e.Contexto)
        {
            Descripcion = "Encendedor", Categoria = "Kiosco", Proveedor = "Bic",
            CostoTexto = "500", MargenTexto = "50", StockInicialTexto = "20"
        };

        await pantalla.CrearCommand.ExecuteAsync(null);

        Assert.Null(pantalla.MensajeError);
        Assert.Null(e.Servicios.Comercio.BuscarProductos(null).Single().FechaVencimiento);
        Assert.Equal(string.Empty, pantalla.Filas.Single().TextoVencimiento);
    }
}
