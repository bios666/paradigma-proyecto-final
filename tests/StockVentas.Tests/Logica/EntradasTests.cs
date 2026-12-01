namespace StockVentas.Tests.Logica;

public class EntradasTests
{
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
