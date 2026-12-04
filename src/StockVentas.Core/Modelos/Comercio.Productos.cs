namespace StockVentas.Core.Modelos;

public partial class Comercio
{
    // POLIMORFISMO (SOBRECARGA, polimorfismo estático): BuscarProducto por código interno o por código de barras.
    public Producto? BuscarProducto(long codigo) => _productos.FirstOrDefault(p => p.Activo && p.Codigo == codigo);

    public Producto? BuscarProducto(string? codigoBarras) =>
        string.IsNullOrWhiteSpace(codigoBarras) ? null : _productos.FirstOrDefault(p => p.Activo && p.TieneCodigoBarras(codigoBarras));

    public IReadOnlyList<Producto> BuscarProductos(string? texto) =>
        Filtrar(_productos.Where(p => p.Activo), texto)
            .OrderBy(p => p.Descripcion, OrdenProductos.Instancia).ThenBy(p => p.Codigo).ToList();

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

    public IReadOnlyList<Producto> ProductosDeCategoria(string? categoria) =>
        _productos.Where(p => p.Activo && Cadenas.Normalizar(p.Categoria) == Cadenas.Normalizar(categoria))
                  .OrderBy(p => p.Descripcion, OrdenProductos.Instancia).ToList();

    public IReadOnlyList<Producto> AvisosDeVencimiento =>
        _productos.Where(p => p.Activo && p.Cantidad > 0 && (p.EstaVencido(_reloj.Ahora) || p.EstaPorVencer(_reloj.Ahora)))
                  .OrderBy(p => p.FechaVencimiento)
                  .ToList();

    public IReadOnlyList<Producto> ProductosConPocoStock =>
        _productos.Where(p => p.Activo && p.TienePocoStock).OrderBy(p => p.Cantidad).ToList();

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

    public Producto ModificarProducto(Empleado? usuario, long codigo, DatosProducto datos)
    {
        var admin = ExigirAdministrador(usuario);
        var producto = ProductoActivo(codigo);
        ValidarCodigoBarrasLibre(datos.CodigoBarras, producto);

        producto.Modificar(datos);
        Registrar(admin, "Modificación de producto", $"Se modificó «{producto.Descripcion}» (código {producto.Codigo}).");
        return producto;
    }

    public void BorrarProducto(Empleado? usuario, long codigo)
    {
        var admin = ExigirAdministrador(usuario);
        var producto = ProductoActivo(codigo);
        producto.DarDeBaja();
        Registrar(admin, "Baja de producto", $"Se dio de baja «{producto.Descripcion}» (código {producto.Codigo}).");
    }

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

    public int QuitarPromociones(Empleado? usuario)
    {
        var admin = ExigirAdministrador(usuario);
        var conPromocion = _productos.Where(p => p.Activo && p.TienePromocion).ToList();
        foreach (var producto in conPromocion) producto.AplicarPromocion(0);
        if (conPromocion.Count > 0)
            Registrar(admin, "Promociones quitadas", $"Se quitaron las promociones de {conPromocion.Count} producto(s).");
        return conPromocion.Count;
    }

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
