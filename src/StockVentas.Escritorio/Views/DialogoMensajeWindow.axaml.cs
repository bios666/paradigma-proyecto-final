using Avalonia.Controls;
using Avalonia.Interactivity;

namespace StockVentas.Escritorio.Views;

public enum TipoDialogo
{
    Informacion,
    Error,
    Pregunta,
    Peligro
}

/// <summary>Cuadro de mensaje propio: información, error o pregunta de confirmación.</summary>
public partial class DialogoMensajeWindow : Window
{
    public DialogoMensajeWindow() => InitializeComponent();

    public DialogoMensajeWindow(string titulo, string mensaje, TipoDialogo tipo,
        string textoAceptar = "Aceptar", string? textoCancelar = null) : this()
    {
        Title = titulo;
        Encabezado.Text = titulo;
        Cuerpo.Text = mensaje;

        BotonAceptar.Content = textoAceptar;
        if (textoCancelar != null)
        {
            BotonCancelar.Content = textoCancelar;
            BotonCancelar.IsVisible = true;
        }

        switch (tipo)
        {
            case TipoDialogo.Error:
                Encabezado.Classes.Add("encabezadoError");
                BotonAceptar.Classes.Add("navegar");
                break;
            case TipoDialogo.Peligro:
                Encabezado.Classes.Add("encabezadoError");
                BotonAceptar.Classes.Add("peligro");
                break;
            case TipoDialogo.Pregunta:
                Encabezado.Classes.Add("encabezadoInfo");
                BotonAceptar.Classes.Add("confirmar");
                break;
            default:
                Encabezado.Classes.Add("encabezadoInfo");
                BotonAceptar.Classes.Add("navegar");
                break;
        }
    }

    private void Aceptar_Click(object? sender, RoutedEventArgs e) => Close(true);
    private void Cancelar_Click(object? sender, RoutedEventArgs e) => Close(false);
}
