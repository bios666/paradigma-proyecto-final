using System.IO.Compression;
using StockVentas.Infrastructure.Almacenamiento;
using StockVentas.Infrastructure.Rutas;

namespace StockVentas.Tests.Infraestructura;

public class RespaldoYBloqueoTests
{
    private static void Producto(EntornoDisco d, Administrador admin, string descripcion)
    {
        d.Comercio.AnadirProducto(admin, new DatosProducto(descripcion, "Almacén", "Prov", 100m, 10m));
        d.Guardar();
    }

    [Fact]
    public void El_respaldo_es_un_zip_con_el_archivo_de_datos()
    {
        using var d = new EntornoDisco();
        d.CrearAdministrador();

        var nombre = d.Respaldos.CrearRespaldo("manual");

        Assert.Single(d.Respaldos.Listar());
        using var zip = ZipFile.OpenRead(Path.Combine(d.Rutas.CarpetaRespaldos, nombre));
        Assert.NotNull(zip.GetEntry(RepositorioJson.NombreArchivo));
    }

    [Fact]
    public void Restaurar_devuelve_los_datos_al_estado_de_la_copia()
    {
        using var d = new EntornoDisco();
        var admin = d.CrearAdministrador();
        Producto(d, admin, "Yerba");
        var copia = d.Respaldos.CrearRespaldo("antes");
        Producto(d, admin, "Fideos");

        d.Respaldos.Restaurar(copia);
        var c = d.Reiniciar();

        Assert.Equal("Yerba", Assert.Single(c.BuscarProductos(null)).Descripcion);
        Assert.Contains(d.Respaldos.Listar(), r => r.Nombre.Contains("antes-de-restaurar"));
    }

    [Fact]
    public void Se_conservan_solo_las_ultimas_copias()
    {
        using var d = new EntornoDisco(copiasAConservar: 3);
        d.CrearAdministrador();
        for (var i = 0; i < 5; i++)
        {
            d.Respaldos.CrearRespaldo("manual");
            d.Reloj.Avanzar(TimeSpan.FromSeconds(1));
        }

        var copias = d.Respaldos.Listar();
        Assert.Equal(3, copias.Count);
        Assert.Contains("090004", copias[0].Nombre);
    }

    [Fact]
    public void Una_copia_danada_no_se_restaura_y_no_toca_los_datos()
    {
        using var d = new EntornoDisco();
        var admin = d.CrearAdministrador();
        Producto(d, admin, "Yerba");

        var rutaZip = Path.Combine(d.Rutas.CarpetaRespaldos, "20260101-000000-mala.zip");
        using (var zip = ZipFile.Open(rutaZip, ZipArchiveMode.Create))
        {
            using var escritor = new StreamWriter(zip.CreateEntry(RepositorioJson.NombreArchivo).Open());
            escritor.Write("no es json");
        }

        Assert.Throws<AlmacenamientoException>(() => d.Respaldos.Restaurar("20260101-000000-mala.zip"));
        Assert.Single(d.Reiniciar().BuscarProductos(null));
    }

    [Fact]
    public void Una_copia_incompleta_no_se_restaura()
    {
        using var d = new EntornoDisco();
        var rutaZip = Path.Combine(d.Rutas.CarpetaRespaldos, "20260101-000000-incompleta.zip");
        Directory.CreateDirectory(d.Rutas.CarpetaRespaldos);
        using (var zip = ZipFile.Open(rutaZip, ZipArchiveMode.Create))
        {
            using var escritor = new StreamWriter(zip.CreateEntry("otro.json").Open());
            escritor.Write("{}");
        }

        Assert.Throws<AlmacenamientoException>(() => d.Respaldos.Restaurar("20260101-000000-incompleta.zip"));
    }

    [Fact]
    public void No_se_aceptan_nombres_de_copia_con_ruta()
    {
        using var d = new EntornoDisco();
        Assert.Throws<AlmacenamientoException>(() => d.Respaldos.Restaurar(".." + Path.DirectorySeparatorChar + "x.zip"));
    }

    [Fact]
    public void La_copia_automatica_se_hace_una_vez_por_dia()
    {
        using var d = new EntornoDisco();
        d.CrearAdministrador();

        Assert.NotNull(d.Respaldos.CrearRespaldoDiarioSiCorresponde());
        Assert.Null(d.Respaldos.CrearRespaldoDiarioSiCorresponde());

        d.Reloj.Avanzar(TimeSpan.FromDays(1));
        Assert.NotNull(d.Respaldos.CrearRespaldoDiarioSiCorresponde());
    }

    [Fact]
    public void Cerrar_caja_con_el_servicio_real_crea_la_copia_previa()
    {
        using var d = new EntornoDisco();
        var admin = d.CrearAdministrador();
        var empleado = d.Comercio.AnadirEmpleado(admin, new DatosEmpleado("Juan", "Pérez", 30111222, "juan", "clave123"));
        d.Comercio.AbrirCaja(empleado, 0m);
        d.Guardar();

        d.Comercio.CerrarCaja(empleado, 0m);

        Assert.Contains(d.Respaldos.Listar(), r => r.Nombre.Contains("antes-de-cerrar-caja"));
    }

    [Fact]
    public void El_bloqueo_impide_una_segunda_instancia_y_se_libera_al_cerrar()
    {
        using var t = new CarpetaTemporal();
        var rutas = new RutasApp(t.Ruta);

        var primero = BloqueoInstancia.Intentar(rutas);
        Assert.NotNull(primero);
        Assert.Null(BloqueoInstancia.Intentar(rutas));

        primero!.Dispose();
        using var tercero = BloqueoInstancia.Intentar(rutas);
        Assert.NotNull(tercero);
    }

    [Fact]
    public void La_carpeta_por_defecto_esta_fuera_del_programa_y_se_llama_StockVentas()
    {
        var ruta = RutasApp.RutaPorDefecto();
        Assert.EndsWith("StockVentas", ruta);
        Assert.NotEqual(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar), ruta);
    }
}
