using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;

namespace StockVentas.Escritorio.Soporte;

/// <summary>
/// Campo de fecha: mientras se escribe pone las barras solas («31122026» → «31/12/2026»). Se activa en la vista con
/// <c>soporte:MascaraFecha.Activa="True"</c>; cómo queda la fecha lo decide <see cref="Entradas.MascaraFecha"/>.
/// </summary>
public static class MascaraFecha
{
    public static readonly AttachedProperty<bool> ActivaProperty =
        AvaloniaProperty.RegisterAttached<TextBox, bool>("Activa", typeof(MascaraFecha));

    public static bool GetActiva(TextBox campo) => campo.GetValue(ActivaProperty);
    public static void SetActiva(TextBox campo, bool activa) => campo.SetValue(ActivaProperty, activa);

    /// <summary>Lo que tenía cada campo la última vez, para saber si se escribió o se borró.</summary>
    private static readonly ConditionalWeakTable<TextBox, string> TextoAnterior = new();

    static MascaraFecha()
    {
        ActivaProperty.Changed.AddClassHandler<TextBox>((campo, e) =>
        {
            campo.TextChanged -= AlCambiar;
            if (e.NewValue is not true) return;
            campo.MaxLength = 10; // dd/mm/aaaa
            campo.TextChanged += AlCambiar;
        });
    }

    // Se acomoda después de que el campo termina de procesar la tecla: así el cursor queda donde corresponde.
    private static void AlCambiar(object? origen, TextChangedEventArgs e)
    {
        if (origen is TextBox campo) Dispatcher.UIThread.Post(() => Acomodar(campo));
    }

    private static void Acomodar(TextBox campo)
    {
        var texto = campo.Text ?? string.Empty;
        var anterior = TextoAnterior.TryGetValue(campo, out var guardado) ? guardado : string.Empty;
        var fecha = Entradas.MascaraFecha(texto, escribiendo: texto.Length > anterior.Length);
        TextoAnterior.AddOrUpdate(campo, fecha);
        if (fecha == texto) return;

        // El cursor queda después de los mismos números que tenía antes (al final, si se estaba escribiendo al final).
        var cursor = Math.Clamp(campo.CaretIndex, 0, texto.Length);
        var nuevoCursor = cursor == texto.Length ? fecha.Length : DespuesDeNumeros(fecha, texto[..cursor].Count(char.IsAsciiDigit));
        campo.SetCurrentValue(TextBox.TextProperty, fecha);
        campo.ClearSelection();
        campo.CaretIndex = nuevoCursor;
    }

    private static int DespuesDeNumeros(string fecha, int numeros)
    {
        var posicion = 0;
        for (var vistos = 0; posicion < fecha.Length && vistos < numeros; posicion++)
            if (char.IsAsciiDigit(fecha[posicion])) vistos++;
        return posicion;
    }
}
