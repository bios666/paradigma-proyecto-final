using StockVentas.Escritorio.Soporte;

namespace StockVentas.Escritorio.ViewModels;

/// <summary>
/// Precios y promociones (administrador): la lista de productos con su precio, la promoción y el precio final;
/// la promoción del producto elegido; quitar todas las promociones; y el ajuste de precios por categoría.
/// Cada botón le envía un mensaje al <see cref="Comercio"/>.
/// </summary>
public partial class PreciosPromocionesViewModel : ViewModelBase
{
    private Comercio Comercio => Contexto.Servicios.Comercio;

    public ObservableCollection<FilaPrecio> Filas { get; } = new();
    public ObservableCollection<string> Categorias { get; } = new();

    [ObservableProperty] private string _busqueda = string.Empty;
    [ObservableProperty] private string? _mensajeOk;

    // Promoción del producto seleccionado
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AplicarPromocionCommand))]
    private FilaPrecio? _seleccionado;

    [ObservableProperty] private decimal? _descuento = 0;
    [ObservableProperty] private string _textoSeleccionado = "Elegí un producto de la lista.";

    // Ajuste de precios por categoría
    [ObservableProperty] private string? _categoria;
    [ObservableProperty] private decimal? _ajuste = 0;

    public PreciosPromocionesViewModel(ContextoApp contexto) : base(contexto)
    {
        foreach (var categoria in Comercio.Categorias) Categorias.Add(categoria);
        Actualizar();
    }

    partial void OnBusquedaChanged(string value) => Actualizar();

    partial void OnSeleccionadoChanged(FilaPrecio? value)
    {
        TextoSeleccionado = value == null ? "Elegí un producto de la lista." : value.Nombre;
        if (value != null) Descuento = value.PorcentajePromocion;
    }

    private void Actualizar(long? mantenerElegido = null)
    {
        var elegido = mantenerElegido ?? Seleccionado?.Codigo;
        Filas.Clear();
        foreach (var producto in Comercio.BuscarProductos(Busqueda).Take(500))
            Filas.Add(FilaPrecio.De(producto));
        Seleccionado = Filas.FirstOrDefault(f => f.Codigo == elegido);
    }

    private bool HaySeleccionado => Seleccionado != null;

    [RelayCommand(CanExecute = nameof(HaySeleccionado))]
    private async Task AplicarPromocionAsync() => await EjecutarAsync(async () =>
    {
        MensajeError = MensajeOk = null;
        if (Seleccionado is not { } fila) return;
        var porcentaje = Descuento ?? 0;

        var admin = Contexto.Sesion.Usuario;
        var producto = Contexto.Servicios.Ejecutar(c => c.AplicarPromocion(admin, fila.Codigo, porcentaje));
        MensajeOk = porcentaje == 0
            ? $"«{producto.Descripcion}» quedó sin promoción: {Formato.Precio(producto.PrecioFinal, producto.UnidadMedida)}."
            : $"«{producto.Descripcion}» tiene {Formato.Porcentaje(porcentaje)} de descuento: " +
              $"{Formato.Precio(producto.PrecioFinal, producto.UnidadMedida)} → {Formato.Precio(producto.PrecioConPromocion, producto.UnidadMedida)}.";
        Actualizar(producto.Codigo);
        await Task.CompletedTask;
    });

    [RelayCommand]
    private async Task QuitarTodasAsync() => await EjecutarAsync(async () =>
    {
        MensajeError = MensajeOk = null;
        var conPromocion = Comercio.BuscarProductos(null).Count(p => p.TienePromocion);
        if (conPromocion == 0)
        {
            MensajeOk = "Ningún producto tiene promoción.";
            return;
        }
        var confirmado = await Contexto.Dialogos.Confirmar("Quitar todas las promociones",
            $"¿Querés quitar las promociones de {conPromocion} producto(s)? Vuelven a su precio normal.",
            "Sí, quitar", "No", peligro: true);
        if (!confirmado) return;

        var admin = Contexto.Sesion.Usuario;
        var quitadas = Contexto.Servicios.Ejecutar(c => c.QuitarPromociones(admin));
        MensajeOk = $"Se quitaron las promociones de {quitadas} producto(s).";
        Actualizar();
        if (Seleccionado != null) Descuento = 0;
    });

    [RelayCommand]
    private async Task AplicarAjusteAsync() => await EjecutarAsync(async () =>
    {
        MensajeError = MensajeOk = null;
        if (string.IsNullOrWhiteSpace(Categoria))
        {
            MensajeError = "Elegí la categoría a la que querés ajustarle los precios.";
            return;
        }
        var porcentaje = Ajuste ?? 0;
        if (porcentaje == 0)
        {
            MensajeError = "Escribí el porcentaje del ajuste (por ejemplo 10 para subir o -5 para bajar).";
            return;
        }
        var categoria = Categoria;
        var cantidad = Comercio.ProductosDeCategoria(categoria).Count;
        if (cantidad == 0)
        {
            MensajeError = $"No hay productos en la categoría «{categoria}».";
            return;
        }

        var verbo = porcentaje > 0 ? "subir" : "bajar";
        var confirmado = await Contexto.Dialogos.Confirmar("Ajustar precios",
            $"Vas a {verbo} un {Formato.Porcentaje(Math.Abs(porcentaje))} el precio de {cantidad} producto(s) de «{categoria}». " +
            "El costo queda igual y se recalcula el margen. ¿Continuar?",
            "Sí, ajustar", "No");
        if (!confirmado) return;

        var admin = Contexto.Sesion.Usuario;
        var ajustados = Contexto.Servicios.Ejecutar(c => c.AjustarPreciosDeCategoria(admin, categoria, porcentaje));
        MensajeOk = $"Se ajustaron {ajustados.Count} producto(s) de «{categoria}» un {(porcentaje > 0 ? "+" : "")}{Formato.Porcentaje(porcentaje)}.";
        Ajuste = 0;
        Actualizar();
    });
}
