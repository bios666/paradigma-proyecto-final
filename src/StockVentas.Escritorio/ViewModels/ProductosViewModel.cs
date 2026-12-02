using StockVentas.Escritorio.Soporte;

namespace StockVentas.Escritorio.ViewModels;

public enum PestanaProductos { Listado, Alta, Baja, Modificar, Restock }

/// <summary>
/// Productos (administrador), como los dibujos: pestañas Listado, Dar de Alta Producto, Dar de Baja Producto,
/// Modificar Producto y Restock. Cada botón le envía un mensaje al <see cref="Comercio"/>; la pantalla solo lee lo
/// que se escribe y muestra lo que el producto calcula.
/// </summary>
public partial class ProductosViewModel : ViewModelBase
{
    public const string TodasLasCategorias = "Todas las categorías";

    private Comercio Comercio => Contexto.Servicios.Comercio;

    [ObservableProperty] private string? _mensajeOk;

    // ================= Pestañas =================

    [ObservableProperty] private PestanaProductos _pestana = PestanaProductos.Listado;

    public bool EnListado => Pestana == PestanaProductos.Listado;
    public bool EnAlta => Pestana == PestanaProductos.Alta;
    public bool EnBaja => Pestana == PestanaProductos.Baja;
    public bool EnModificar => Pestana == PestanaProductos.Modificar;
    public bool EnRestock => Pestana == PestanaProductos.Restock;

    /// <summary>El buscador de arriba filtra el listado y la lista de productos para dar de baja o modificar.</summary>
    public bool MostrarBuscador => EnListado || MostrarListaElegir;

    /// <summary>El formulario completo se ve al dar de alta y, una vez elegido el producto, al modificar.</summary>
    public bool MostrarFormulario => EnAlta || (EnModificar && HayElegido);

    public bool MostrarConfirmarModificacion => EnModificar && HayElegido;
    public bool MostrarBaja => EnBaja && HayElegido;

    /// <summary>Dar de baja o modificar, todavía sin elegir el producto: se ve la lista de productos disponibles.</summary>
    public bool MostrarListaElegir => (EnBaja || EnModificar) && !HayElegido;

    /// <summary>Ya se eligió el producto a dar de baja o modificar: se puede volver a la lista para elegir otro.</summary>
    public bool MostrarElegirOtro => (EnBaja || EnModificar) && HayElegido;

    partial void OnPestanaChanged(PestanaProductos value)
    {
        OnPropertyChanged(nameof(EnListado));
        OnPropertyChanged(nameof(EnAlta));
        OnPropertyChanged(nameof(EnBaja));
        OnPropertyChanged(nameof(EnModificar));
        OnPropertyChanged(nameof(EnRestock));
        AvisarCambiosDeVista();
    }

    private void AvisarCambiosDeVista()
    {
        OnPropertyChanged(nameof(MostrarFormulario));
        OnPropertyChanged(nameof(MostrarConfirmarModificacion));
        OnPropertyChanged(nameof(MostrarBaja));
        OnPropertyChanged(nameof(MostrarListaElegir));
        OnPropertyChanged(nameof(MostrarElegirOtro));
        OnPropertyChanged(nameof(MostrarBuscador));
    }

    [RelayCommand] private void VerListado() => CambiarA(PestanaProductos.Listado);
    [RelayCommand] private void VerAlta() => CambiarA(PestanaProductos.Alta);
    [RelayCommand] private void VerBaja() => CambiarA(PestanaProductos.Baja);
    [RelayCommand] private void VerModificar() => CambiarA(PestanaProductos.Modificar);
    [RelayCommand] private void VerRestock() => CambiarA(PestanaProductos.Restock);

    private void CambiarA(PestanaProductos pestana)
    {
        MensajeError = MensajeOk = null;
        Pestana = pestana;
        Busqueda = string.Empty;
        QuitarElegido();
        LimpiarFormulario();
        LimpiarRestock();
        ActualizarListado();
        ActualizarSugerencias();
    }

    public ProductosViewModel(ContextoApp contexto) : base(contexto)
    {
        Unidades.Add(new OpcionUnidad(UnidadMedida.Unidad, Formato.Nombre(UnidadMedida.Unidad)));
        Unidades.Add(new OpcionUnidad(UnidadMedida.Kg, Formato.Nombre(UnidadMedida.Kg)));
        _unidadElegida = Unidades[0];
        CargarCategorias();
        ActualizarListado();
    }

    private void CargarCategorias()
    {
        var categorias = Comercio.Categorias;
        Categorias.Clear();
        foreach (var categoria in categorias) Categorias.Add(categoria);
        var filtro = CategoriaFiltro;
        CategoriasFiltro.Clear();
        CategoriasFiltro.Add(TodasLasCategorias);
        foreach (var categoria in categorias) CategoriasFiltro.Add(categoria);
        CategoriaFiltro = CategoriasFiltro.Contains(filtro) ? filtro : TodasLasCategorias;
    }

    // ================= Buscador de arriba =================

    [ObservableProperty] private string _busqueda = string.Empty;

    partial void OnBusquedaChanged(string value)
    {
        if (EnListado) ActualizarListado();
        else ActualizarSugerencias();
    }

    // ================= Listado =================

    public ObservableCollection<FilaProductoListado> Filas { get; } = new();
    public ObservableCollection<string> CategoriasFiltro { get; } = new();
    [ObservableProperty] private string _categoriaFiltro = TodasLasCategorias;
    [ObservableProperty] private bool _hayProductos;

    partial void OnCategoriaFiltroChanged(string value) => ActualizarListado();

    /// <summary>En orden alfabético y, entre los del mismo nombre, de la medida menor a la mayor.</summary>
    private void ActualizarListado()
    {
        Filas.Clear();
        var hoy = Comercio.Ahora;
        var categoria = string.IsNullOrEmpty(CategoriaFiltro) || CategoriaFiltro == TodasLasCategorias
            ? null : Cadenas.Normalizar(CategoriaFiltro);
        foreach (var producto in Comercio.BuscarProductos(Busqueda)
                     .Where(p => categoria == null || Cadenas.Normalizar(p.Categoria) == categoria).Take(500))
            Filas.Add(new FilaProductoListado(producto, hoy));
        HayProductos = Filas.Count > 0;
    }

    // ================= Elegir el producto (dar de baja y modificar) =================

    /// <summary>Productos disponibles para elegir (todos, o los que coinciden con el buscador de arriba).</summary>
    public ObservableCollection<FilaElegirProducto> Sugerencias { get; } = new();
    [ObservableProperty] private bool _haySugerencias;

    private long? _codigoElegido;
    [ObservableProperty] private bool _hayElegido;

    partial void OnHayElegidoChanged(bool value) => AvisarCambiosDeVista();

    // Datos que se muestran (sin editar) al dar de baja
    [ObservableProperty] private string _bajaDescripcion = string.Empty;
    [ObservableProperty] private string _bajaCodigoBarras = string.Empty;
    [ObservableProperty] private string _bajaProveedor = string.Empty;
    [ObservableProperty] private string _bajaDetalle = string.Empty;

    private void ActualizarSugerencias()
    {
        Sugerencias.Clear();
        if (MostrarListaElegir)
        {
            foreach (var producto in Comercio.BuscarProductos(Busqueda).Take(500))
                Sugerencias.Add(new FilaElegirProducto(producto, Elegir));
        }
        HaySugerencias = Sugerencias.Count > 0;
    }

    private Task Elegir(FilaElegirProducto fila)
    {
        MensajeError = MensajeOk = null;
        var producto = Comercio.BuscarProducto(fila.Codigo);
        if (producto == null) MensajeError = "Ese producto ya no está disponible.";
        else ElegirProducto(producto);
        return Task.CompletedTask;
    }

    /// <summary>Elige el producto a dar de baja o modificar.</summary>
    private void ElegirProducto(Producto producto)
    {
        _codigoElegido = producto.Codigo;
        BajaDescripcion = producto.Descripcion;
        BajaCodigoBarras = producto.CodigoBarras ?? "(sin código de barras)";
        BajaProveedor = producto.Proveedor;
        BajaDetalle = $"Stock: {Formato.Stock(producto.Cantidad, producto.UnidadMedida)} · " +
                      $"Precio de venta: {Formato.Precio(producto.PrecioFinal, producto.UnidadMedida)} · {producto.Categoria}";
        if (EnModificar) CargarFormulario(producto);
        HayElegido = true;
        Sugerencias.Clear();
        HaySugerencias = false;
    }

    private void QuitarElegido()
    {
        _codigoElegido = null;
        HayElegido = false;
        BajaDescripcion = BajaCodigoBarras = BajaProveedor = BajaDetalle = string.Empty;
    }

    /// <summary>«Elegir otro producto»: vuelve a la lista sin guardar nada.</summary>
    [RelayCommand]
    private void ElegirOtro()
    {
        MensajeError = MensajeOk = null;
        QuitarElegido();
        LimpiarFormulario();
        ActualizarSugerencias();
    }

    // ================= Formulario (dar de alta y modificar) =================

    [ObservableProperty] private string _descripcion = string.Empty;
    [ObservableProperty] private string _codigoBarras = string.Empty;
    [ObservableProperty] private string _proveedor = string.Empty;
    [ObservableProperty] private string _fechaVencimientoTexto = string.Empty;
    [ObservableProperty] private string _marca = string.Empty;
    [ObservableProperty] private string _stockInicialTexto = "0";
    [ObservableProperty] private string _stockMinimoTexto = StockMinimoInicial;
    [ObservableProperty] private string _diasAvisoTexto = DiasAvisoInicial;

    public ObservableCollection<string> Categorias { get; } = new();
    [ObservableProperty] private string? _categoria;

    public ObservableCollection<OpcionUnidad> Unidades { get; } = new();
    [ObservableProperty] private OpcionUnidad? _unidadElegida;

    [ObservableProperty] private string _costoTexto = string.Empty;
    [ObservableProperty] private string _margenTexto = string.Empty;
    [ObservableProperty] private string _precioFinalTexto = string.Empty;
    [ObservableProperty] private string _textoGanancia = string.Empty;
    [ObservableProperty] private bool _gananciaInvalida;

    /// <summary>Solo por kg: precio de venta por kg / 1000. Se recalcula solo (no se escribe).</summary>
    [ObservableProperty] private string _precioPorGramoTexto = string.Empty;

    private static readonly string DiasAvisoInicial = ReglasSistema.DiasAvisoVencimientoInicial.ToString();
    private static readonly string StockMinimoInicial = ReglasSistema.UmbralPocoStockInicial.ToString();

    public bool PorPeso => UnidadElegida?.Unidad == UnidadMedida.Kg;
    public string EtiquetaCosto => PorPeso ? "Precio de costo por kg" : "Precio de costo por unidad";
    public string EtiquetaPrecio => PorPeso ? "Precio de venta por kg" : "Precio de venta por unidad";
    public string EtiquetaStock => PorPeso ? "Stock inicial (kg)" : "Stock inicial (unidades)";
    public string EtiquetaStockMinimo => PorPeso ? "Stock mínimo para el aviso (kg)" : "Stock mínimo para el aviso (unidades)";

    partial void OnUnidadElegidaChanged(OpcionUnidad? value)
    {
        // De «Kg» a «Unidad»: se oculta el precio por gramo y vuelven las etiquetas «por unidad».
        OnPropertyChanged(nameof(PorPeso));
        OnPropertyChanged(nameof(EtiquetaCosto));
        OnPropertyChanged(nameof(EtiquetaPrecio));
        OnPropertyChanged(nameof(EtiquetaStock));
        OnPropertyChanged(nameof(EtiquetaStockMinimo));
        Recalcular();
    }

    // ---- Precio de costo, margen y precio de venta están enlazados ----
    // Se escribe el margen y se calcula el precio de venta, o se escribe el precio de venta y se calcula el margen.
    // Manda el último de los dos que escribió la persona.
    private enum Fuente { Ninguna, Margen, PrecioFinal }
    private Fuente _fuente = Fuente.Ninguna;
    private bool _calculando;

    // Margen exacto calculado por el sistema. En pantalla se muestra con 2 decimales (36,36), pero se guarda
    // completo (36,3636…) para que el precio de venta quede exactamente como se escribió.
    private decimal? _margenExacto;
    private string? _margenExactoTexto;

    partial void OnCostoTextoChanged(string value) => Recalcular();

    partial void OnMargenTextoChanged(string value)
    {
        if (_calculando) return;
        _fuente = Fuente.Margen;
        Recalcular();
    }

    partial void OnPrecioFinalTextoChanged(string value)
    {
        if (_calculando) return;
        _fuente = Fuente.PrecioFinal;
        Recalcular();
    }

    private bool LeerMargen(out decimal margen)
    {
        if (_margenExacto is { } exacto && MargenTexto == _margenExactoTexto)
        {
            margen = exacto;
            return true;
        }
        return Entradas.TryMonto(MargenTexto, out margen);
    }

    /// <summary>Completa el campo que no escribió la persona, la ganancia y (por kg) el precio por gramo.</summary>
    private void Recalcular()
    {
        if (_calculando) return;
        _calculando = true;
        try
        {
            TextoGanancia = string.Empty;
            GananciaInvalida = false;
            if (!Entradas.TryMonto(CostoTexto, out var costo) || costo <= 0) return;

            decimal precioFinal;
            if (_fuente == Fuente.PrecioFinal)
            {
                if (!Entradas.TryMonto(PrecioFinalTexto, out precioFinal)) return;
                if (precioFinal <= costo)
                {
                    GananciaInvalida = true;
                    TextoGanancia = "El precio de venta tiene que ser mayor que el precio de costo: si no, no hay ganancia.";
                    return;
                }
                PonerMargen(Calculo.MargenPara(costo, precioFinal));
            }
            else if (_fuente == Fuente.Margen)
            {
                if (!LeerMargen(out var margen)) return;
                precioFinal = Calculo.PrecioFinal(costo, margen);
                PrecioFinalTexto = Formato.NumeroEditable(precioFinal);
            }
            else return;

            TextoGanancia = $"Ganancia por {(PorPeso ? "kg" : "unidad")}: {Formato.Moneda(precioFinal - costo)} " +
                            $"(margen {Formato.NumeroEditable(Math.Round((precioFinal / costo - 1m) * 100m, 2))}%)";
        }
        finally
        {
            _calculando = false;
            ActualizarPrecioPorGramo();
        }
    }

    /// <summary>Precio por gramo = precio de venta por kg / 1000 (se redondea solo al mostrarlo).</summary>
    private void ActualizarPrecioPorGramo() =>
        PrecioPorGramoTexto = PorPeso && Entradas.TryMonto(PrecioFinalTexto, out var precioPorKg) && precioPorKg > 0
            ? Formato.Moneda(Calculo.PrecioPorGramo(precioPorKg))
            : string.Empty;

    private void PonerMargen(decimal exacto)
    {
        _margenExacto = exacto;
        _margenExactoTexto = Formato.NumeroEditable(Math.Round(exacto, 2, MidpointRounding.AwayFromZero));
        MargenTexto = _margenExactoTexto;
    }

    /// <summary>Lee el formulario. Devuelve null y deja el mensaje de error si algo está mal escrito.</summary>
    private DatosProducto? LeerFormulario(decimal stockInicial)
    {
        if (!Entradas.TryMonto(CostoTexto, out var costo) || costo <= 0)
        {
            MensajeError = "Escribí el precio de costo con números, mayor a 0 (por ejemplo 1200 o 1.200,50).";
            return null;
        }

        decimal margen;
        if (_fuente == Fuente.PrecioFinal && !string.IsNullOrWhiteSpace(PrecioFinalTexto))
        {
            if (!Entradas.TryMonto(PrecioFinalTexto, out var precioFinal))
            {
                MensajeError = "Escribí el precio de venta con números (por ejemplo 1500 o 1.500,50).";
                return null;
            }
            if (precioFinal <= costo)
            {
                MensajeError = "El precio de venta tiene que ser mayor que el precio de costo: si no, no hay ganancia.";
                return null;
            }
            margen = Calculo.MargenPara(costo, precioFinal);
        }
        else if (!LeerMargen(out margen))
        {
            MensajeError = "Escribí el margen de ganancia en porcentaje (por ejemplo 40) o el precio de venta.";
            return null;
        }

        decimal stockMinimo;
        if (PorPeso)
        {
            if (!Entradas.TryNumero(StockMinimoTexto, out stockMinimo))
            {
                MensajeError = "Escribí el stock mínimo en kg, con números (por ejemplo 2 o 0,5). Cuando quede esa cantidad o menos, se avisa.";
                return null;
            }
        }
        else if (!Entradas.TryEntero(StockMinimoTexto, out var unidadesMinimas))
        {
            MensajeError = "Escribí el stock mínimo con un número entero de unidades (por ejemplo 5). Cuando queden esas o menos, se avisa.";
            return null;
        }
        else stockMinimo = unidadesMinimas;

        if (!Entradas.TryEntero(DiasAvisoTexto, out var diasAviso))
        {
            MensajeError = "Escribí con cuántos días de anticipación avisar el vencimiento, con un número (por ejemplo 7).";
            return null;
        }
        DateTime? vence = null;
        if (!string.IsNullOrWhiteSpace(FechaVencimientoTexto))
        {
            if (!Entradas.TryFecha(FechaVencimientoTexto, out var fecha))
            {
                MensajeError = "Escribí la fecha de vencimiento como día/mes/año (por ejemplo 31/12/2026), o dejala vacía si el producto no vence.";
                return null;
            }
            vence = fecha;
        }
        return new DatosProducto(Descripcion, Categoria ?? string.Empty, Proveedor, costo, margen,
            string.IsNullOrWhiteSpace(CodigoBarras) ? null : CodigoBarras, stockMinimo,
            CantidadInicial: stockInicial, Marca: Marca, FechaVencimiento: vence, DiasAvisoVencimiento: diasAviso,
            UnidadMedida: UnidadElegida?.Unidad ?? UnidadMedida.Unidad);
    }

    private void CargarFormulario(Producto producto)
    {
        Descripcion = producto.Descripcion;
        Marca = producto.Marca;
        Categoria = producto.Categoria;
        Proveedor = producto.Proveedor;
        UnidadElegida = Unidades.First(u => u.Unidad == producto.UnidadMedida);
        // Al modificar manda el margen guardado (completo): si cambia el costo, el precio de venta acompaña.
        _calculando = true;
        CostoTexto = Formato.NumeroEditable(producto.PrecioCosto);
        PonerMargen(producto.MargenGanancia);
        _calculando = false;
        _fuente = Fuente.Margen;
        Recalcular();
        CodigoBarras = producto.CodigoBarras ?? string.Empty;
        FechaVencimientoTexto = producto.FechaVencimiento is { } vence ? Formato.Dia(vence) : string.Empty;
        DiasAvisoTexto = producto.DiasAvisoVencimiento.ToString();
        StockMinimoTexto = Formato.CantidadEditable(producto.UmbralPocoStock);
    }

    private void LimpiarFormulario()
    {
        _calculando = true;
        Descripcion = Marca = Proveedor = CostoTexto = MargenTexto = PrecioFinalTexto = CodigoBarras = FechaVencimientoTexto = string.Empty;
        Categoria = null;
        UnidadElegida = Unidades[0];
        _calculando = false;
        _fuente = Fuente.Ninguna;
        _margenExacto = null;
        _margenExactoTexto = null;
        TextoGanancia = string.Empty;
        GananciaInvalida = false;
        PrecioPorGramoTexto = string.Empty;
        StockInicialTexto = "0";
        StockMinimoTexto = StockMinimoInicial;
        DiasAvisoTexto = DiasAvisoInicial;
    }

    // ================= Dar de Alta Producto =================

    [RelayCommand]
    private async Task CrearAsync() => await EjecutarAsync(async () =>
    {
        MensajeError = MensajeOk = null;
        decimal stock;
        if (PorPeso)
        {
            if (!Entradas.TryNumero(StockInicialTexto, out stock))
            {
                MensajeError = "Escribí el stock inicial en kg, con números (por ejemplo 12,5; 0 si todavía no hay).";
                return;
            }
        }
        else if (!Entradas.TryEntero(StockInicialTexto, out var unidades))
        {
            MensajeError = "El stock inicial debe ser un número entero de unidades (0 si todavía no hay).";
            return;
        }
        else stock = unidades;

        var datos = LeerFormulario(stock);
        if (datos == null) return;

        var admin = Contexto.Sesion.Usuario;
        var creado = Contexto.Servicios.Ejecutar(c => c.AnadirProducto(admin, datos));

        MensajeOk = $"Se dio de alta «{creado.Descripcion}» (código {creado.Codigo}). " +
                    $"Precio de venta: {Formato.Precio(creado.PrecioFinal, creado.UnidadMedida)}.";
        LimpiarFormulario();
        CargarCategorias();
        ActualizarListado();
        await Task.CompletedTask;
    });

    // ================= Modificar Producto =================

    [RelayCommand]
    private async Task ConfirmarModificacionAsync() => await EjecutarAsync(async () =>
    {
        MensajeError = MensajeOk = null;
        if (_codigoElegido is not { } codigo)
        {
            MensajeError = "Primero buscá y elegí el producto que querés modificar.";
            return;
        }
        // El stock no se modifica acá: cambia vendiendo o con «Restock».
        var datos = LeerFormulario(0);
        if (datos == null) return;

        var admin = Contexto.Sesion.Usuario;
        var producto = Contexto.Servicios.Ejecutar(c => c.ModificarProducto(admin, codigo, datos));
        MensajeOk = $"Se guardaron los cambios de «{producto.Descripcion}». " +
                    $"Precio de venta: {Formato.Precio(producto.PrecioFinal, producto.UnidadMedida)}.";
        QuitarElegido();
        LimpiarFormulario();
        CargarCategorias();
        ActualizarListado();
        ActualizarSugerencias();
        await Task.CompletedTask;
    });

    // ================= Dar de Baja Producto =================

    [RelayCommand]
    private async Task DarDeBajaAsync() => await EjecutarAsync(async () =>
    {
        MensajeError = MensajeOk = null;
        if (_codigoElegido is not { } codigo)
        {
            MensajeError = "Primero buscá y elegí el producto que querés dar de baja.";
            return;
        }
        var descripcion = BajaDescripcion;
        var confirmado = await Contexto.Dialogos.Confirmar("Dar de baja el producto",
            $"¿Querés dar de baja «{descripcion}»? Deja de aparecer para vender, pero se conserva en las ventas anteriores.",
            "Sí, dar de baja", "No", peligro: true);
        if (!confirmado) return;

        var admin = Contexto.Sesion.Usuario;
        Contexto.Servicios.Ejecutar(c => c.BorrarProducto(admin, codigo));
        MensajeOk = $"Se dio de baja «{descripcion}».";
        QuitarElegido();
        ActualizarListado();
        ActualizarSugerencias();
    });

    // ================= Restock =================

    [ObservableProperty] private string _restockDescripcion = string.Empty;
    [ObservableProperty] private string _restockCodigoBarras = string.Empty;
    public ObservableCollection<FilaElegirProducto> RestockSugerencias { get; } = new();
    [ObservableProperty] private bool _hayRestockSugerencias;

    /// <summary>Se está eligiendo de la lista: el mensaje explica qué hacer.</summary>
    [ObservableProperty] private bool _mostrarRestockAyuda;

    private long? _codigoRestock;
    [ObservableProperty] private bool _restockEncontrado;
    [ObservableProperty] private bool _restockNoRegistrado;
    [ObservableProperty] private string _restockMensaje = string.Empty;
    [ObservableProperty] private string _restockInfo = string.Empty;

    [ObservableProperty] private string _restockCantidadTexto = string.Empty;
    [ObservableProperty] private string _restockCostoTexto = string.Empty;
    [ObservableProperty] private string _restockFechaTexto = string.Empty;
    [ObservableProperty] private string _restockPrecioNuevo = string.Empty;
    [ObservableProperty] private string _etiquetaRestockCantidad = "Cantidad (unidades)";
    [ObservableProperty] private string _etiquetaRestockCosto = "Precio de costo por unidad";

    partial void OnRestockDescripcionChanged(string value) => BuscarParaRestock();
    partial void OnRestockCodigoBarrasChanged(string value) => BuscarParaRestock();
    partial void OnRestockCostoTextoChanged(string value) => ActualizarPrecioNuevo();

    /// <summary>
    /// Busca mientras se escribe: por código de barras exacto o por descripción (exacta, o una sola coincidencia).
    /// Sin escribir nada se ven todos los productos disponibles; si hay varias coincidencias, se ven esas. En los
    /// dos casos se elige de la lista. Si no hay ninguna, el producto no está registrado.
    /// </summary>
    private void BuscarParaRestock()
    {
        _codigoRestock = null;
        RestockEncontrado = RestockNoRegistrado = false;
        RestockMensaje = RestockInfo = RestockPrecioNuevo = string.Empty;
        RestockSugerencias.Clear();
        HayRestockSugerencias = MostrarRestockAyuda = false;
        if (!EnRestock) return;

        var codigoBarras = RestockCodigoBarras.Trim();
        var descripcion = RestockDescripcion.Trim();
        if (codigoBarras.Length == 0 && descripcion.Length == 0)
        {
            foreach (var p in Comercio.BuscarProductos(null).Take(500)) RestockSugerencias.Add(new FilaElegirProducto(p, ElegirParaRestock));
            HayRestockSugerencias = RestockSugerencias.Count > 0;
            MostrarRestockAyuda = true;
            RestockMensaje = HayRestockSugerencias
                ? "Elegí el producto de la lista, o escribí su descripción o código de barras."
                : "Todavía no hay productos. Dalos de alta en «Dar de Alta Producto».";
            return;
        }

        var producto = codigoBarras.Length > 0 ? Comercio.BuscarProducto(codigoBarras) : null;
        if (producto == null && descripcion.Length > 0)
        {
            var buscado = Cadenas.Normalizar(descripcion);
            var coincidencias = Comercio.BuscarProductos(descripcion)
                .Where(p => Cadenas.Normalizar(p.Descripcion).Contains(buscado)).ToList();
            producto = coincidencias.FirstOrDefault(p => Cadenas.Normalizar(p.Descripcion) == buscado)
                       ?? (coincidencias.Count == 1 ? coincidencias[0] : null);
            if (producto == null && coincidencias.Count > 1)
            {
                foreach (var p in coincidencias.Take(500)) RestockSugerencias.Add(new FilaElegirProducto(p, ElegirParaRestock));
                HayRestockSugerencias = MostrarRestockAyuda = true;
                RestockMensaje = "Hay varios productos con esa descripción: elegí uno.";
                return;
            }
        }

        if (producto == null)
        {
            RestockNoRegistrado = true;
            RestockMensaje = "Producto NO registrado. Dirigite a la sección «Dar de Alta Producto».";
            return;
        }
        MostrarEncontrado(producto);
    }

    private Task ElegirParaRestock(FilaElegirProducto fila)
    {
        var producto = Comercio.BuscarProducto(fila.Codigo);
        if (producto != null)
        {
            RestockSugerencias.Clear();
            HayRestockSugerencias = MostrarRestockAyuda = false;
            MostrarEncontrado(producto);
        }
        return Task.CompletedTask;
    }

    private void MostrarEncontrado(Producto producto)
    {
        _codigoRestock = producto.Codigo;
        RestockEncontrado = true;
        RestockMensaje = $"Producto encontrado: {producto.Descripcion}" +
                         (producto.CodigoBarras != null ? $" (código de barras {producto.CodigoBarras})" : "");
        RestockInfo = $"Stock actual: {Formato.Stock(producto.Cantidad, producto.UnidadMedida)} · " +
                      $"Precio de venta: {Formato.Precio(producto.PrecioFinal, producto.UnidadMedida)}";
        EtiquetaRestockCantidad = producto.SeVendePorPeso ? "Cantidad (kg)" : "Cantidad (unidades)";
        EtiquetaRestockCosto = producto.SeVendePorPeso ? "Precio de costo por kg" : "Precio de costo por unidad";
        RestockCantidadTexto = string.Empty;
        RestockCostoTexto = Formato.NumeroEditable(producto.PrecioCosto);
        RestockFechaTexto = producto.FechaVencimiento is { } vence ? Formato.Dia(vence) : string.Empty;
        ActualizarPrecioNuevo();
    }

    /// <summary>Si cambia el costo, el precio de venta se recalcula con el mismo margen: se avisa cómo queda.</summary>
    private void ActualizarPrecioNuevo()
    {
        RestockPrecioNuevo = string.Empty;
        if (_codigoRestock is not { } codigo || Comercio.BuscarProducto(codigo) is not { } producto) return;
        if (!Entradas.TryMonto(RestockCostoTexto, out var costo) || costo <= 0 || costo == producto.PrecioCosto) return;
        RestockPrecioNuevo = $"Con ese costo, el precio de venta pasa de {Formato.Precio(producto.PrecioFinal, producto.UnidadMedida)} " +
                             $"a {Formato.Precio(Calculo.PrecioFinal(costo, producto.MargenGanancia), producto.UnidadMedida)} (mismo margen).";
    }

    /// <summary>«Elegir otro producto»: vuelve a la lista de productos sin reponer nada.</summary>
    [RelayCommand]
    private void ElegirOtroRestock()
    {
        MensajeError = MensajeOk = null;
        LimpiarRestock();
    }

    /// <summary>«Producto NO registrado»: lleva a «Dar de Alta Producto» con lo que se escribió.</summary>
    [RelayCommand]
    private void IrAAlta()
    {
        var (descripcion, codigoBarras) = (RestockDescripcion.Trim(), RestockCodigoBarras.Trim());
        CambiarA(PestanaProductos.Alta);
        Descripcion = descripcion;
        CodigoBarras = codigoBarras;
    }

    [RelayCommand]
    private async Task ConfirmarRestockAsync() => await EjecutarAsync(async () =>
    {
        MensajeError = MensajeOk = null;
        if (_codigoRestock is not { } codigo || Comercio.BuscarProducto(codigo) is not { } producto)
        {
            MensajeError = "Primero escribí la descripción o el código de barras de un producto registrado.";
            return;
        }

        decimal cantidad;
        if (producto.SeVendePorPeso)
        {
            if (!Entradas.TryNumero(RestockCantidadTexto, out cantidad) || cantidad <= 0)
            {
                MensajeError = "Escribí cuántos kg ingresaron (un número mayor a 0, por ejemplo 12,5).";
                return;
            }
        }
        else if (!Entradas.TryEntero(RestockCantidadTexto, out var unidades) || unidades <= 0)
        {
            MensajeError = "Escribí cuántas unidades ingresaron (un número entero mayor a 0).";
            return;
        }
        else cantidad = unidades;

        decimal? costo = null;
        if (!string.IsNullOrWhiteSpace(RestockCostoTexto))
        {
            if (!Entradas.TryMonto(RestockCostoTexto, out var nuevoCosto) || nuevoCosto <= 0)
            {
                MensajeError = "Escribí el precio de costo con números, mayor a 0 (o dejalo como está).";
                return;
            }
            if (nuevoCosto != producto.PrecioCosto) costo = nuevoCosto;
        }

        DateTime? vence = null;
        if (!string.IsNullOrWhiteSpace(RestockFechaTexto))
        {
            if (!Entradas.TryFecha(RestockFechaTexto, out var fecha))
            {
                MensajeError = "Escribí la fecha de vencimiento como día/mes/año (por ejemplo 31/12/2026), o dejala vacía.";
                return;
            }
            if (fecha.Date != producto.FechaVencimiento?.Date) vence = fecha;
        }

        var usuario = Contexto.Sesion.Usuario;
        var repuesto = Contexto.Servicios.Ejecutar(c => c.ReponerStock(usuario, codigo, cantidad, costo, vence));
        MensajeOk = $"Ingresaron {Formato.Stock(cantidad, repuesto.UnidadMedida)} de «{repuesto.Descripcion}». " +
                    $"Stock actual: {Formato.Stock(repuesto.Cantidad, repuesto.UnidadMedida)}." +
                    (costo != null ? $" Precio de venta: {Formato.Precio(repuesto.PrecioFinal, repuesto.UnidadMedida)}." : "");
        LimpiarRestock();
        ActualizarListado();
        await Task.CompletedTask;
    });

    /// <summary>Deja todo vacío y vuelve a mostrar la lista de productos.</summary>
    private void LimpiarRestock()
    {
        RestockDescripcion = RestockCodigoBarras = string.Empty;
        RestockCantidadTexto = RestockCostoTexto = RestockFechaTexto = RestockPrecioNuevo = string.Empty;
        BuscarParaRestock();
    }
}
