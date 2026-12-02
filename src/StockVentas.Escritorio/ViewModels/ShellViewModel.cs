using StockVentas.Escritorio.Soporte;

namespace StockVentas.Escritorio.ViewModels;

/// <summary>Marco principal después de iniciar sesión: menú lateral y pantalla activa.</summary>
public partial class ShellViewModel : ViewModelBase
{
    public string NombreUsuario { get; }
    public string Rol { get; }

    /// <summary>Fecha de hoy, debajo del nombre del empleado.</summary>
    public string FechaHoy { get; }
    public ObservableCollection<ItemMenu> Menu { get; }

    [ObservableProperty]
    private ViewModelBase? _contenido;

    // ---- Botón «⚠️ Advertencias»: productos vencidos o por vencer, productos que llegaron a su stock mínimo,
    //      ventas de productos vencidos e intentos fallidos para entrar a la administración ----

    /// <summary>El botón de advertencias solo lo ve el administrador.</summary>
    public bool EsAdministrador { get; }

    public ObservableCollection<Advertencia> Advertencias { get; } = new();

    [ObservableProperty] private bool _hayAdvertencias;
    /// <summary>Hay algo grave (producto vencido o sin stock, venta de un vencido o ingreso bloqueado).</summary>
    [ObservableProperty] private bool _hayGraves;

    /// <summary>Advertencias que todavía no se marcaron como vistas: es el número sobre el ícono ⚠️.</summary>
    [ObservableProperty] private int _cantidadNuevas;
    [ObservableProperty] private bool _hayNuevas;
    [ObservableProperty] private string _textoNuevas = string.Empty;
    [ObservableProperty] private string _resumenVencimientos = string.Empty;
    [ObservableProperty] private string _resumenStock = string.Empty;
    [ObservableProperty] private string _textoIntentosPermitidos = string.Empty;
    [ObservableProperty] private string _resumenAdvertencias = string.Empty;

    public ShellViewModel(ContextoApp contexto) : base(contexto)
    {
        var usuario = contexto.Sesion.Usuario!;
        NombreUsuario = usuario.EsAdministrador ? "Administración" : usuario.NombreCompleto;
        Rol = usuario.Rol; // POLIMORFISMO: cada tipo de empleado dice su rol
        FechaHoy = Formato.Dia(contexto.Servicios.Comercio.Ahora);

        EsAdministrador = usuario.EsAdministrador;

        // El menú depende del rol: el administrador gestiona (no vende ni tiene caja); el empleado vende y maneja su caja.
        Menu = EsAdministrador
            ? new ObservableCollection<ItemMenu>
            {
                new("Inicio", () => new InicioViewModel(contexto), Elegir),
                new("Cajas", () => new CajasViewModel(contexto), Elegir),
                new("Historial", () => new HistorialViewModel(contexto), Elegir),
                new("Reportes", () => new ReportesViewModel(contexto), Elegir),
                new("Clientes", () => new ClientesViewModel(contexto), Elegir),
                new("Empleados", () => new EmpleadosViewModel(contexto), Elegir),
                new("Productos", () => new ProductosViewModel(contexto), Elegir),
                new("Precios y promociones", () => new PreciosPromocionesViewModel(contexto), Elegir),
                new("Configuración", () => new ConfiguracionViewModel(contexto), Elegir),
                new("Mi cuenta", () => new MiCuentaViewModel(contexto), Elegir)
            }
            // Menú del empleado (como el dibujo): Caja, Ventas, Cuentas Corrientes y Salidas. Abajo, sobre «Cerrar Sesión»,
            // está el botón «Administrador». El empleado no cambia su contraseña: se la cambia el administrador.
            : new ObservableCollection<ItemMenu>
            {
                new(TituloCaja, () => new CajaViewModel(contexto), Elegir),
                new("Ventas", () => new VentasPantallaViewModel(contexto), Elegir),
                new("Cuentas Corrientes", () => new ClientesViewModel(contexto), Elegir),
                new("Salidas", () => new SalidasViewModel(contexto), Elegir)
            };

        // Permite que una pantalla lleve a otra (por ejemplo, de «Ventas» a «Caja»).
        contexto.IrAMenu = titulo =>
        {
            var item = Menu.FirstOrDefault(m => m.Titulo == titulo);
            if (item != null) Elegir(item);
        };

        if (EsAdministrador) ActualizarAdvertencias();

        Elegir(Menu[0]);
    }

    /// <summary>Título del menú del empleado para su caja.</summary>
    public const string TituloCaja = "Caja";

    public const string TituloCajaAbierta = "Primero cerrá tu caja";

    public const string MensajeCajaAbierta =
        "Tenés la caja abierta. Antes de cerrar la sesión o salir del programa tenés que cerrarla: entrá a «Caja», contá el efectivo, escribilo y tocá «Cerrar mi caja».";

    /// <summary>
    /// Botón «Administrador» del menú del empleado: abre una segunda ventana donde el administrador inicia su propia
    /// sesión, sin cerrar la del empleado.
    /// </summary>
    [RelayCommand]
    private void AbrirAdministracion() => Contexto.AbrirAdministracion?.Invoke();

    /// <summary>Muestra el error de la caja abierta y lleva a la pantalla de la caja.</summary>
    public async Task AvisarCajaAbiertaAsync()
    {
        await Contexto.Dialogos.Error(TituloCajaAbierta, MensajeCajaAbierta);
        Contexto.IrAMenu?.Invoke(TituloCaja);
    }

    [RelayCommand]
    private void ActualizarAdvertencias()
    {
        var comercio = Contexto.Servicios.Comercio;
        var hoy = comercio.Ahora;
        var admin = (Administrador)Contexto.Sesion.Usuario!;
        Advertencias.Clear();

        // Se juntan todas con la fecha que muestran y después se ordenan de la más vieja a la más nueva.
        var lista = new List<(DateTime Fecha, Advertencia Advertencia)>();

        // 1) Productos en stock que ya vencieron o están por vencer (los pregunta cada producto).
        foreach (var producto in comercio.AvisosDeVencimiento)
        {
            var vence = Formato.Dia(producto.FechaVencimiento!.Value);
            var dias = producto.DiasParaVencer(hoy) ?? 0;
            var vencido = producto.EstaVencido(hoy);
            lista.Add((producto.FechaVencimiento.Value.Date, new Advertencia(
                vencido ? $"Venció el {vence}" : dias == 0 ? $"Vence hoy ({vence})" : $"Vence el {vence} (en {dias} {(dias == 1 ? "día" : "días")})",
                vencido ? "Producto vencido" : "Producto por vencer",
                $"{producto.Descripcion} (código {producto.Codigo}) · quedan {Formato.Stock(producto.Cantidad, producto.UnidadMedida)}",
                TipoAdvertencia.ProductoVencido, vencido, !admin.VioAviso(producto.ClaveAvisoVencimiento(hoy)))));
        }

        // 2) Productos que llegaron a su stock mínimo (o se quedaron sin stock). No tienen fecha: van con la de hoy.
        foreach (var producto in comercio.ProductosConPocoStock)
        {
            var agotado = producto.Cantidad <= 0;
            lista.Add((hoy, new Advertencia(
                $"Stock mínimo: {Formato.Stock(producto.UmbralPocoStock, producto.UnidadMedida)}",
                agotado ? "Producto sin stock" : "Producto con poco stock",
                $"{producto.Descripcion} (código {producto.Codigo}) · " +
                (agotado ? "no queda nada" : $"quedan {Formato.Stock(producto.Cantidad, producto.UnidadMedida)}"),
                TipoAdvertencia.PocoStock, agotado, !admin.VioAviso(producto.ClaveAvisoStock))));
        }

        // 3) Lo que quedó registrado: ventas de productos vencidos (con quién vendió) e intentos de ingreso.
        foreach (var entrada in comercio.Advertencias(Contexto.Sesion.Usuario))
        {
            var (titulo, tipo, grave) = entrada.Accion switch
            {
                Comercio.AccionVentaVencido => ($"Vendió un producto vencido: {entrada.Usuario}", TipoAdvertencia.VentaVencido, true),
                Comercio.AccionIntentosExcedidos => ("Límite superado: ingreso bloqueado", TipoAdvertencia.Bloqueo, true),
                _ => ("Intento fallido", TipoAdvertencia.IntentoFallido, false)
            };
            lista.Add((entrada.Fecha,
                new Advertencia(Formato.Fecha(entrada.Fecha), titulo, entrada.Detalle, tipo, grave, !admin.VioEvento(entrada.Fecha))));
        }

        foreach (var (_, advertencia) in lista.OrderBy(x => x.Fecha))
            Advertencias.Add(advertencia);

        int Contar(TipoAdvertencia tipo) => Advertencias.Count(a => a.Tipo == tipo);
        var vencidos = Advertencias.Count(a => a.Tipo == TipoAdvertencia.ProductoVencido && a.EsGrave);
        var porVencer = Contar(TipoAdvertencia.ProductoVencido) - vencidos;
        var sinStock = Advertencias.Count(a => a.Tipo == TipoAdvertencia.PocoStock && a.EsGrave);
        var pocoStock = Contar(TipoAdvertencia.PocoStock) - sinStock;
        var ventasVencidas = Contar(TipoAdvertencia.VentaVencido);
        var fallidos = Contar(TipoAdvertencia.IntentoFallido);
        var bloqueos = Contar(TipoAdvertencia.Bloqueo);

        HayAdvertencias = Advertencias.Count > 0;
        HayGraves = Advertencias.Any(a => a.EsGrave);
        CantidadNuevas = Advertencias.Count(a => a.EsNueva);
        HayNuevas = CantidadNuevas > 0;
        TextoNuevas = CantidadNuevas switch
        {
            0 => "No hay advertencias nuevas.",
            1 => "Tenés 1 advertencia nueva.",
            _ => $"Tenés {CantidadNuevas} advertencias nuevas."
        };
        ResumenVencimientos =
            $"Productos vencidos: {vencidos}. Por vencer: {porVencer}. Ventas de productos vencidos: {ventasVencidas}.";
        ResumenStock = $"Productos con poco stock: {pocoStock}. Sin stock: {sinStock}.";
        TextoIntentosPermitidos =
            $"Intentos permitidos: {comercio.IntentosPermitidos} seguidos. Al superarlos, el ingreso a la administración se bloquea 1 minuto.";
        ResumenAdvertencias = $"Intentos fallidos registrados: {fallidos}. Veces que se superó el límite: {bloqueos}.";
    }

    /// <summary>«Marcar como visto»: el número del ícono vuelve a 0 hasta que haya algo nuevo.</summary>
    [RelayCommand]
    private async Task MarcarComoVistoAsync() => await EjecutarAsync(async () =>
    {
        var usuario = Contexto.Sesion.Usuario;
        Contexto.Servicios.Ejecutar(c => c.MarcarAdvertenciasVistas(usuario));
        ActualizarAdvertencias();
        await Task.CompletedTask;
    });

    private void Elegir(ItemMenu elegido)
    {
        foreach (var item in Menu) item.EsActivo = ReferenceEquals(item, elegido);
        Contenido = elegido.CrearPantalla();
    }

    [RelayCommand]
    private async Task CerrarSesionAsync()
    {
        // Regla: nadie cierra la sesión con su caja abierta.
        if (Contexto.Sesion.TieneCajaAbierta)
        {
            await AvisarCajaAbiertaAsync();
            return;
        }

        var aviso = Contexto.Sesion.TieneCarritoConProductos
            ? "Tenés una venta sin confirmar: si cerrás la sesión, se pierde. ¿Querés cerrar igual?"
            : "¿Querés cerrar tu sesión?";
        var confirmado = await Contexto.Dialogos.Confirmar("Cerrar sesión", aviso, "Sí, cerrar", "No");
        if (confirmado) Contexto.Navegador.CerrarSesion();
    }
}

public enum TipoAdvertencia { ProductoVencido, PocoStock, VentaVencido, IntentoFallido, Bloqueo }

/// <summary>Un renglón del panel de advertencias. Las graves se muestran en rojo; las nuevas llevan la marca «NUEVA».</summary>
public sealed record Advertencia(string Fecha, string Titulo, string Detalle, TipoAdvertencia Tipo, bool EsGrave, bool EsNueva);
