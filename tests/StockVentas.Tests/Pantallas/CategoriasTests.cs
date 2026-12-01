using System.Text.Json.Nodes;
using StockVentas.Infrastructure.Almacenamiento;

namespace StockVentas.Tests.Pantallas;

/// <summary>Las categorías escritas a mano antes de la lista fija se unifican con las de la lista.</summary>
public class CategoriasTests
{
    [Theory]
    [InlineData("Embutido", "Embutidos")]
    [InlineData("Panaficado", "Panificados")]
    [InlineData("panificados", "Panificados")]
    [InlineData("ALMACEN", "Almacén")]
    [InlineData("Golosina", "Golosinas")]
    [InlineData("Libreria", "Librería")]
    [InlineData("Pastas", "Pastas")]   // no se parece a ninguna: queda como está
    [InlineData("Lácteos", "Lácteos")]
    public void Se_unifica_con_la_categoria_de_la_lista(string escrita, string esperada) =>
        Assert.Equal(esperada, Categorias.Unificar(escrita));

    [Fact]
    public void Un_producto_nuevo_guarda_la_categoria_de_la_lista()
    {
        using var e = new EntornoPantallas();
        var salame = e.CrearProducto("Salame", categoria: "embutido");
        Assert.Equal("Embutidos", salame.Categoria);
        Assert.Equal(ReglasSistema.CategoriasPredeterminadas, e.Servicios.Comercio.Categorias);
    }

    [Fact]
    public void Al_abrir_el_programa_las_categorias_viejas_se_unifican_y_no_aparecen_repetidas()
    {
        using var e = new EntornoPantallas();
        var pan = e.CrearProducto("Pan", categoria: "Panificados");
        var salchicha = e.CrearProducto("Salchicha", categoria: "Embutidos");
        e.CrearProducto("Fideos", categoria: "Pastas");

        // Se simula un archivo de antes, con las categorías escritas a mano.
        var archivo = Path.Combine(e.Rutas.CarpetaDatos, RepositorioJson.NombreArchivo);
        var datos = JsonNode.Parse(File.ReadAllText(archivo))!;
        foreach (var producto in datos["Productos"]!.AsArray())
        {
            if ((string?)producto!["Descripcion"] == "Pan") producto["Categoria"] = "Panaficado";
            if ((string?)producto["Descripcion"] == "Salchicha") producto["Categoria"] = "Embutido";
        }
        File.WriteAllText(archivo, datos.ToJsonString());

        var comercio = new Contenedor(e.Rutas).Comercio;

        Assert.Equal("Panificados", comercio.BuscarProducto(pan.Codigo)!.Categoria);
        Assert.Equal("Embutidos", comercio.BuscarProducto(salchicha.Codigo)!.Categoria);
        Assert.DoesNotContain("Embutido", comercio.Categorias);
        Assert.DoesNotContain("Panaficado", comercio.Categorias);
        Assert.Equal("Pastas", comercio.Categorias.Last()); // la que no se parece a ninguna sigue apareciendo
        Assert.Contains(comercio.ConsultarBitacora(e.Admin), b => b.Accion == "Categorías unificadas" && b.Detalle.Contains("Panaficado → Panificados"));

        // Quedó guardado.
        Assert.Equal("Panificados", new Contenedor(e.Rutas).Comercio.BuscarProducto(pan.Codigo)!.Categoria);
    }
}
