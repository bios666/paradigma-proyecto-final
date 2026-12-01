namespace StockVentas.Core.Modelos;

/// <summary>Comercio: productos y stock (anadir/borrar/modificarProductos del diagrama).</summary>
public partial class Comercio
{
    // ================= Consultas =================

    /// <summary>SOBRECARGA (polimorfismo estático): se busca por código interno…</summary>
    public Producto? BuscarProducto(long codigo) => _productos.FirstOrDefault(p => p.Activo && p.Codigo == codigo);

    /// <summary>…o por código de barras (el lector escribe el código como si fuera el teclado).</summary>
    public Producto? BuscarProducto(string? codigoBarras) =>
        string.IsNullOrWhiteSpace(codigoBarras) ? null : _productos.FirstOrDefault(p => p.Activo && p.TieneCodigoBarras(codigoBarras));

    /// <summary>
    /// Busca por código, código de barras o texto en descripción, categoría o proveedor. Devuelve la lista en
    /// orden alfabético y, entre productos del mismo nombre, de la medida menor a la mayor (<see cref="OrdenProductos"/>).
    /// </summary>
    public IReadOnlyList<Producto> BuscarProductos(string? texto) =>
        Filtrar(_productos.Where(p => p.Activo), texto)
            .OrderBy(p => p.Descripcion, OrdenProductos.Instancia).ThenBy(p => p.Codigo).ToList();

    /// <summary>
    /// Categorías para elegir: las predeterminadas (en su orden) y después las que ya usan otros productos.
    /// </summary>
    public IReadOnlyList<string> Categorias
    {
        get
        {
            var lista = ReglasSistema.CategoriasPredeterminadas.ToList();
            var enUso = _productos.Where(p => p.Activo).Select(p => p.Categoria)
                .Where(c => !lista.Any(x => Cadenas.Normalizar(x) == Cadenas.Normalizar(c)))
                .DistinctBy(Cadenas.Normalizar)
                .OrderBy(c => Cadenas.Normalizar(c), StringComparer.Ordinal);
            lista.AddRange(enUso);
            return lista;
        }
    }

    /// <summary>Productos activos de una categoría (sin distinguir mayúsculas ni acentos).</summary>
    public IReadOnlyList<Producto> ProductosDeCategoria(string? categoria) =>
        _productos.Where(p => p.Activo && Cadenas.Normalizar(p.Categoria) == Cadenas.Normalizar(categoria))
                  .OrderBy(p => p.Descripcion, OrdenProductos.Instancia).ToList();

    /// <summary>
    /// Productos que todavía tienen stock y ya vencieron o están dentro de sus días de aviso.
    /// Primero los que vencen (o vencieron) antes.
    /// </summary>
    public IReadOnlyList<Producto> AvisosDeVencimiento =>
        _productos.Where(p => p.Activo && p.Cantidad > 0 && (p.EstaVencido(_reloj.Ahora) || p.EstaPorVencer(_reloj.Ahora)))
                  .OrderBy(p => p.FechaVencimiento)
                  .ToList();

    public IReadOnlyList<Producto> ProductosConPocoStock =>
        _productos.Where(p => p.Activo && p.TienePocoStock).OrderBy(p => p.Cantidad).ToList();

    // ================= Altas, cambios y bajas (solo el administrador) =================

    public Producto AnadirProducto(Empleado? usuario, DatosProducto datos)
    {
        var admin = ExigirAdministrador(usuario);
        ValidarCodigoBarrasLibre(datos.CodigoBarras, null);

        var producto = new Producto(_ultimoCodigoProducto + 1, datos);
        _ultimoCodigoProducto = producto.Codigo;
        _productos.Add(producto);
        Registrar(admin, "Alta de producto", $"Se creó «{producto.Descripcion}» (código {producto.Codigo}).");
        return producto;
    }

    /// <summary>Modifica los datos del producto. El stock solo cambia por ventas o por re-stock.</summary>
    public Producto ModificarProducto(Empleado? usuario, long codigo, DatosProducto datos)
    {
        var admin = ExigirAdministrador(usuario);
        var producto = ProductoActivo(codigo);
        ValidarCodigoBarrasLibre(datos.CodigoBarras, producto);

        producto.Modificar(datos);
        Registrar(admin, "Modificación de producto", $"Se modificó «{producto.Descripcion}» (código {producto.Codigo}).");
        return producto;
    }

    /// <summary>Baja lógica: deja de aparecer, pero se conserva en las ventas anteriores.</summary>
    public void BorrarProducto(Empleado? usuario, long codigo)
    {
        var admin = ExigirAdministrador(usuario);
        var producto = ProductoActivo(codigo);
        producto.DarDeBaja();
        Registrar(admin, "Baja de producto", $"Se dio de baja «{producto.Descripcion}» (código {producto.Codigo}).");
    }

    /// <summary>
    /// Ingreso de mercadería (re-stock). Lo puede hacer cualquier usuario con sesión. Opcionalmente cambia el
    /// costo (el precio final acompaña, porque el margen queda igual) y la fecha de vencimiento.
    /// </summary>
    public Producto ReponerStock(Empleado? usuario, long codigo, decimal cantidad, decimal? nuevoCosto = null,
        DateTime? nuevaFechaVencimiento = null)
    {
        var quien = ExigirSesion(usuario);
        var producto = ProductoActivo(codigo);
        var costoAntes = producto.PrecioCosto;
        producto.Reponer(cantidad, nuevoCosto, nuevaFechaVencimiento);

        var detalle = $"Ingresaron {Formato.Stock(cantidad, producto.UnidadMedida)} de «{producto.Descripcion}». " +
                      $"Stock actual: {Formato.Stock(producto.Cantidad, producto.UnidadMedida)}.";
        if (producto.PrecioCosto != costoAntes)
            detalle += $" Costo: {Formato.Moneda(costoAntes)} → {Formato.Moneda(producto.PrecioCosto)}.";
        if (nuevaFechaVencimiento is { } vence)
            detalle += $" Vence el {Formato.Dia(vence)}.";
        Registrar(quien, "Re-stock", detalle);
        return producto;
    }

    // ================= Precios y promociones (solo el administrador) =================

    /// <summary>Pone la promoción (descuento en %) de un producto. Con 0 se la quita.</summary>
    public Producto AplicarPromocion(Empleado? usuario, long codigo, decimal porcentaje)
    {
        var admin = ExigirAdministrador(usuario);
        var producto = ProductoActivo(codigo);
        producto.AplicarPromocion(porcentaje);
        Registrar(admin, porcentaje == 0 ? "Promoción quitada" : "Promoción",
            porcentaje == 0
                ? $"«{producto.Descripcion}» volvió a su precio: {Formato.Precio(producto.PrecioFinal, producto.UnidadMedida)}."
                : $"«{producto.Descripcion}»: {Formato.Porcentaje(porcentaje)} de descuento. " +
                  $"Precio {Formato.Precio(producto.PrecioFinal, producto.UnidadMedida)} → {Formato.Precio(producto.PrecioConPromocion, producto.UnidadMedida)}.");
        return producto;
    }

    /// <summary>Quita las promociones de todos los productos. Devuelve cuántos tenían.</summary>
    public int QuitarPromociones(Empleado? usuario)
    {
        var admin = ExigirAdministrador(usuario);
        var conPromocion = _productos.Where(p => p.Activo && p.TienePromocion).ToList();
        foreach (var producto in conPromocion) producto.AplicarPromocion(0);
        if (conPromocion.Count > 0)
            Registrar(admin, "Promociones quitadas", $"Se quitaron las promociones de {conPromocion.Count} producto(s).");
        return conPromocion.Count;
    }

    /// <summary>
    /// Sube (porcentaje positivo) o baja (negativo) el precio final de todos los productos de una categoría.
    /// El costo queda igual y se recalcula el margen. Primero se revisan todos: si alguno quedaría a un precio
    /// menor o igual a su costo, no se cambia ninguno. Antes se hace una copia de seguridad.
    /// </summary>
    public IReadOnlyList<Producto> AjustarPreciosDeCategoria(Empleado? usuario, string? categoria, decimal porcentaje)
    {
        var admin = ExigirAdministrador(usuario);
        if (string.IsNullOrWhiteSpace(categoria))
            throw new ReglaNegocioException("Elegí la categoría.");
        if (porcentaje == 0)
            throw new ReglaNegocioException("Escribí el porcentaje del ajuste (por ejemplo 10 para subir o -5 para bajar).");
        if (porcentaje <= -100)
            throw new ReglaNegocioException("No se puede bajar el precio un 100% o más.");

        var productos = ProductosDeCategoria(categoria);
        if (productos.Count == 0)
            throw new ReglaNegocioException($"No hay productos en la categoría «{categoria.Trim()}».");
        var sinGanancia = productos.Where(p => !p.AdmiteAjuste(porcentaje)).Select(p => $"«{p.Descripcion}»").ToList();
        if (sinGanancia.Count > 0)
            throw new ReglaNegocioException(
                $"No se hizo el ajuste: estos productos quedarían a un precio menor o igual a su costo: {string.Join(", ", sinGanancia)}.");

        HacerCopia("antes-de-ajustar-precios");
        foreach (var producto in productos) producto.AjustarPrecio(porcentaje);
        Registrar(admin, "Ajuste de precios",
            $"Categoría «{productos[0].Categoria}»: {(porcentaje > 0 ? "+" : "")}{Formato.Porcentaje(porcentaje)} a {productos.Count} producto(s).");
        return productos;
    }

    private Producto ProductoActivo(long codigo) =>
        BuscarProducto(codigo) ?? throw new ReglaNegocioException("No se encontró ese producto.");

    private void ValidarCodigoBarrasLibre(string? codigoBarras, Producto? propio)
    {
        if (string.IsNullOrWhiteSpace(codigoBarras)) return;
        if (_productos.Any(p => p != propio && p.TieneCodigoBarras(codigoBarras)))
            throw new ReglaNegocioException("Ya hay un producto con ese código de barras.");
    }
}
