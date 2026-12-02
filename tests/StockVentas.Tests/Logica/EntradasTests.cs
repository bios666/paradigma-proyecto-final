namespace StockVentas.Tests.Logica;

public class EntradasTests
{
    [Theory]
    [InlineData("3", true, "3")]
    [InlineData("31", true, "31/")]          // al completar el día aparece la barra
    [InlineData("31/1", true, "31/1")]
    [InlineData("31/12", true, "31/12/")]
    [InlineData("31/12/2026", true, "31/12/2026")]
    [InlineData("31122026", true, "31/12/2026")] // pegado o escrito sin barras
    [InlineData("31/12/20267", true, "31/12/2026")] // el año no pasa de 4 números
    [InlineData("1/", true, "01/")]          // una barra después de un solo número completa con 0
    [InlineData("01/2-", true, "01/02/")]
    [InlineData("31/", false, "31/")]        // al borrar no se agrega la barra…
    [InlineData("31", false, "31")]          // …así se puede seguir borrando
    [InlineData("0/12/2027", false, "0/12/2027")] // al borrar un número en el medio, no se completa con 0
    [InlineData("1/2/27", true, "1/2/27")]   // pegada con barras: se respeta (el año de 2 cifras también se lee)
    [InlineData("3a1b", true, "31/")]        // las letras no entran
    [InlineData("", true, "")]
    public void La_mascara_de_fecha_pone_las_barras_sola(string escrito, bool escribiendo, string esperado) =>
        Assert.Equal(esperado, Entradas.MascaraFecha(escrito, escribiendo));

    [Fact]
    public void Lo_que_arma_la_mascara_se_lee_como_fecha()
    {
        Assert.True(Entradas.TryFecha(Entradas.MascaraFecha("01122027", escribiendo: true), out var fecha));
        Assert.Equal(new DateTime(2027, 12, 1), fecha);
    }

    [Theory]
    [InlineData("1500", 1500)]
    [InlineData("1500,50", 1500.50)]
    [InlineData("1500.50", 1500.50)]
    [InlineData("1.500", 1500)]
    [InlineData("1.500,50", 1500.50)]
    [InlineData("$ 2.000", 2000)]
    [InlineData(" 0 ", 0)]
    [InlineData("1.234.567,8", 1234567.8)]
    public void Montos_validos_se_leen_bien(string texto, double esperado)
    {
        Assert.True(Entradas.TryMonto(texto, out var monto));
        Assert.Equal((decimal)esperado, monto);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    [InlineData("abc")]
    [InlineData("-5")]
    [InlineData("1,2,3")]
    public void Montos_invalidos_se_rechazan(string? texto)
    {
        Assert.False(Entradas.TryMonto(texto, out _));
    }

    [Theory]
    [InlineData("1", 1)]
    [InlineData(" 25 ", 25)]
    [InlineData("0", 0)]
    public void Enteros_validos(string texto, int esperado)
    {
        Assert.True(Entradas.TryEntero(texto, out var valor));
        Assert.Equal(esperado, valor);
    }

    [Theory]
    [InlineData("")]
    [InlineData("-1")]
    [InlineData("1,5")]
    [InlineData("dos")]
    [InlineData(null)]
    public void Enteros_invalidos_se_rechazan(string? texto)
    {
        Assert.False(Entradas.TryEntero(texto, out _));
    }

    [Theory]
    [InlineData("31/12/2026", 2026, 12, 31)]
    [InlineData("1/2/27", 2027, 2, 1)]
    [InlineData(" 05-06-2028 ", 2028, 6, 5)]
    [InlineData("29.02.2028", 2028, 2, 29)]
    public void Fechas_validas(string texto, int anio, int mes, int dia)
    {
        Assert.True(Entradas.TryFecha(texto, out var fecha));
        Assert.Equal(new DateTime(anio, mes, dia), fecha);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("31/02/2026")]
    [InlineData("29/02/2027")]
    [InlineData("12/13/2026")]
    [InlineData("2026-12-31")]
    [InlineData("31/12/226")]
    [InlineData("mañana")]
    public void Fechas_invalidas_se_rechazan(string? texto)
    {
        Assert.False(Entradas.TryFecha(texto, out _));
    }
}
