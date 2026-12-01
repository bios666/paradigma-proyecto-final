namespace StockVentas.Tests.Logica;

public class ProductoTests
{
    [Fact]
    public void PrecioFinal_se_calcula_con_costo_y_margen()
    {
        var e = new Entorno();
        Assert.Equal(1500m, e.NuevoProducto(costo: 1000m, margen: 50m).PrecioFinal);
    }

    [Fact]
    public void Codigo_interno_es_correlativo()
    {
        var e = new Entorno();
        Assert.Equal(1, e.NuevoProducto("A").Codigo);
        Assert.Equal(2, e.NuevoProducto("B").Codigo);
    }

    [Fact]
    public void Margen_cero_es_rechazado()
    {
        var e = new Entorno();
        Assert.Throws<ReglaNegocioException>(() => e.NuevoProducto(margen: 0m));
    }

    [Fact]
    public void Proveedor_es_obligatorio()
    {
        var e = new Entorno();
        Assert.Throws<ReglaNegocioException>(() =>
            e.Comercio.AnadirProducto(e.Admin, new DatosProducto("Yerba", "Almacén", " ", 100m, 10m)));
    }

    [Fact]
    public void Solo_el_administrador_crea_productos()
    {
        var e = new Entorno();
        var empleado = e.NuevoEmpleado();
        Assert.Throws<ReglaNegocioException>(() =>
            e.Comercio.AnadirProducto(empleado, new DatosProducto("Yerba", "Almacén", "Prov", 100m, 10m)));
    }

    [Fact]
    public void Codigo_de_barras_es_opcional_pero_no_se_repite()
    {
        var e = new Entorno();
        e.Comercio.AnadirProducto(e.Admin, new DatosProducto("A", "Almacén", "Prov", 100m, 10m));
        e.Comercio.AnadirProducto(e.Admin, new DatosProducto("B", "Almacén", "Prov", 100m, 10m));
        e.Comercio.AnadirProducto(e.Admin, new DatosProducto("C", "Almacén", "Prov", 100m, 10m, CodigoBarras: "779"));
        Assert.Throws<ReglaNegocioException>(() =>
            e.Comercio.AnadirProducto(e.Admin, new DatosProducto("D", "Almacén", "Prov", 100m, 10m, CodigoBarras: "779")));
    }

    [Fact]
    public void Busqueda_ignora_acentos_y_mayusculas()
    {
        var e = new Entorno();
        e.NuevoProducto("Café Molido");
        e.NuevoProducto("Azúcar");
        Assert.Single(e.Comercio.BuscarProductos("CAFE"));
        Assert.Single(e.Comercio.BuscarProductos("azucar"));
        Assert.Equal(2, e.Comercio.BuscarProductos("almacen").Count);
    }

    [Fact]
    public void Restock_suma_stock_y_actualiza_costo()
    {
        var e = new Entorno();
        var empleado = e.NuevoEmpleado();
        var producto = e.NuevoProducto(costo: 1000m, margen: 50m, stock: 2);

        e.Comercio.ReponerStock(empleado, producto.Codigo, 10, 1200m);

        Assert.Equal(12, producto.Cantidad);
        Assert.Equal(1800m, producto.PrecioFinal);
        Assert.Throws<ReglaNegocioException>(() => e.Comercio.ReponerStock(empleado, producto.Codigo, 0));
    }

    [Fact]
    public void Producto_dado_de_baja_no_aparece_en_busquedas()
    {
        var e = new Entorno();
        var producto = e.NuevoProducto();
        e.Comercio.BorrarProducto(e.Admin, producto.Codigo);
        Assert.Empty(e.Comercio.BuscarProductos(null));
        Assert.Null(e.Comercio.BuscarProducto(producto.Codigo));
    }

    [Fact]
    public void La_marca_es_opcional_se_guarda_y_sirve_para_buscar()
    {
        var e = new Entorno();
        var conMarca = e.Comercio.AnadirProducto(e.Admin,
            new DatosProducto("Yerba 1 kg", "Almacén", "Prov", 100m, 10m, Marca: "  Taragüí "));
        var sinMarca = e.NuevoProducto("Fideos");

        Assert.Equal("Taragüí", conMarca.Marca);
        Assert.Equal(string.Empty, sinMarca.Marca);
        Assert.Same(conMarca, Assert.Single(e.Comercio.BuscarProductos("taragui")));
        Assert.Contains("Taragüí", conMarca.MostrarInfo());

        e.Comercio.ModificarProducto(e.Admin, conMarca.Codigo,
            new DatosProducto("Yerba 1 kg", "Almacén", "Prov", 100m, 10m, Marca: "Playadito"));
        Assert.Equal("Playadito", conMarca.Marca);
    }

    [Fact]
    public void Poco_stock_se_detecta_con_el_umbral()
    {
        var e = new Entorno();
        var poco = e.NuevoProducto("A", stock: 5);
        e.NuevoProducto("B", stock: 6);
        Assert.True(poco.TienePocoStock);
        Assert.Single(e.Comercio.ProductosConPocoStock);
    }
}
