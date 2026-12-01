using Avalonia.Controls;
using Avalonia.Interactivity;
using StockVentas.Escritorio.Soporte;

namespace StockVentas.Escritorio.Views;

/// <summary>Muestra el ticket de una venta y permite imprimirlo o guardarlo como archivo de texto.</summary>
public partial class TicketWindow : Window
{
    private readonly string _texto = string.Empty;
    private readonly string _nombreSugerido = "ticket.txt";

    public TicketWindow() => InitializeComponent();

    public TicketWindow(string texto, string nombreSugerido) : this()
    {
        _texto = texto;
        _nombreSugerido = nombreSugerido;
        Texto.Text = texto;
    }

    private async void Imprimir_Click(object? sender, RoutedEventArgs e)
    {
        var dialogos = new Dialogos(() => this);
        BotonImprimir.IsEnabled = false; // evita mandar dos veces el mismo ticket por un doble clic
        try
        {
            await ImpresionTicket.Imprimir(_texto);
            await dialogos.Informar("Ticket enviado", "El ticket se envió a la impresora.");
        }
        catch (ReglaNegocioException ex)
        {
            await dialogos.Error("No se pudo imprimir", ex.Message);
        }
        finally
        {
            BotonImprimir.IsEnabled = true;
        }
    }

    private async void Guardar_Click(object? sender, RoutedEventArgs e)
    {
        var dialogos = new Dialogos(() => this);
        try
        {
            var ruta = await dialogos.GuardarTexto(_nombreSugerido, _texto);
            if (ruta != null) await dialogos.Informar("Ticket guardado", $"Se guardó en: {ruta}");
        }
        catch (ReglaNegocioException ex)
        {
            await dialogos.Error("No se pudo guardar", ex.Message);
        }
    }

    private void Cerrar_Click(object? sender, RoutedEventArgs e) => Close();
}
