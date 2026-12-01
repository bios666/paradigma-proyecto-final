namespace StockVentas.Tests.Pantallas;

public class ImpresionTests
{
    [Fact]
    public void En_Linux_se_imprime_con_lp()
    {
        var orden = ImpresionTicket.ArmarOrden("/tmp/ticket.txt", esWindows: false, existePrograma: p => p is "lp" or "lpr");

        Assert.Equal("lp", orden.Programa);
        Assert.Equal(new[] { "/tmp/ticket.txt" }, orden.Argumentos);
        Assert.False(orden.UsaShell);
    }

    [Fact]
    public void Si_no_hay_lp_se_usa_lpr()
    {
        var orden = ImpresionTicket.ArmarOrden("/tmp/ticket.txt", false, p => p == "lpr");
        Assert.Equal("lpr", orden.Programa);
    }

    [Fact]
    public void Una_ruta_con_espacios_viaja_como_un_solo_argumento()
    {
        var orden = ImpresionTicket.ArmarOrden("/tmp/mi carpeta/ticket 1.txt", false, p => p == "lp");
        Assert.Equal("/tmp/mi carpeta/ticket 1.txt", Assert.Single(orden.Argumentos));
    }

    [Fact]
    public void En_Windows_se_usa_el_verbo_imprimir_del_sistema()
    {
        var orden = ImpresionTicket.ArmarOrden(@"C:\Temp\ticket.txt", esWindows: true, existePrograma: _ => false);

        Assert.Equal(@"C:\Temp\ticket.txt", orden.Programa);
        Assert.Equal("print", orden.Verbo);
        Assert.True(orden.UsaShell);
    }

    [Fact]
    public void Sin_sistema_de_impresion_se_explica_que_hacer()
    {
        var ex = Assert.Throws<ReglaNegocioException>(() => ImpresionTicket.ArmarOrden("/tmp/t.txt", false, _ => false));
        Assert.Contains("Guardar", ex.Message);
    }
}
