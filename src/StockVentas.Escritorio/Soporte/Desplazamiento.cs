using System.ComponentModel;
using Avalonia.Controls;

namespace StockVentas.Escritorio.Soporte;

/// <summary>
/// Cuando una pantalla abre un panel arriba (editar, corregir, cancelar) desde un botón de la lista de abajo,
/// la vista vuelve al principio para que el panel se vea.
/// </summary>
public static class Desplazamiento
{
    public static void SubirAlActivar(UserControl vista, ScrollViewer desplazador, params string[] propiedades)
    {
        INotifyPropertyChanged? actual = null;

        void AlCambiar(object? origen, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == null || !propiedades.Contains(e.PropertyName)) return;
            var valor = origen?.GetType().GetProperty(e.PropertyName)?.GetValue(origen);
            if (valor is true) desplazador.Offset = default;
        }

        vista.DataContextChanged += (_, _) =>
        {
            if (actual != null) actual.PropertyChanged -= AlCambiar;
            actual = vista.DataContext as INotifyPropertyChanged;
            if (actual != null) actual.PropertyChanged += AlCambiar;
        };
    }
}
