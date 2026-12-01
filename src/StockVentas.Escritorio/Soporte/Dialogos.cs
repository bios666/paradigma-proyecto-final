using System.Text;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using StockVentas.Escritorio.Views;

namespace StockVentas.Escritorio.Soporte;

public interface IDialogos
{
    Task Informar(string titulo, string mensaje);
    Task Error(string titulo, string mensaje);
    Task<bool> Confirmar(string titulo, string mensaje, string textoSi = "Sí", string textoNo = "No", bool peligro = false);

    /// <summary>Muestra el ticket de una venta (con opción de guardarlo como .txt).</summary>
    Task MostrarTicket(string texto, string nombreSugerido);

    /// <summary>Deja elegir dónde guardar un archivo de texto (en la computadora o en un pendrive). Devuelve la ruta o null si se canceló.</summary>
    Task<string?> GuardarTexto(string nombreSugerido, string contenido);
}

public sealed class Dialogos : IDialogos
{
    private readonly Func<Window?> _ventana;

    public Dialogos(Func<Window?> ventana)
    {
        _ventana = ventana;
    }

    public Task Informar(string titulo, string mensaje) =>
        Mostrar(new DialogoMensajeWindow(titulo, mensaje, TipoDialogo.Informacion));

    public Task Error(string titulo, string mensaje) =>
        Mostrar(new DialogoMensajeWindow(titulo, mensaje, TipoDialogo.Error));

    public Task<bool> Confirmar(string titulo, string mensaje, string textoSi = "Sí", string textoNo = "No", bool peligro = false) =>
        Mostrar(new DialogoMensajeWindow(titulo, mensaje, peligro ? TipoDialogo.Peligro : TipoDialogo.Pregunta, textoSi, textoNo));

    public async Task MostrarTicket(string texto, string nombreSugerido)
    {
        var dueno = _ventana();
        if (dueno == null) return;
        await new TicketWindow(texto, nombreSugerido).ShowDialog(dueno);
    }

    public async Task<string?> GuardarTexto(string nombreSugerido, string contenido)
    {
        var dueno = _ventana();
        if (dueno == null) return null;

        var archivo = await dueno.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Guardar archivo",
            SuggestedFileName = nombreSugerido,
            DefaultExtension = "txt",
            FileTypeChoices = new[] { new FilePickerFileType("Archivo de texto") { Patterns = new[] { "*.txt" } } }
        });
        if (archivo == null) return null;

        try
        {
            await using var flujo = await archivo.OpenWriteAsync();
            flujo.SetLength(0); // si el archivo ya existía, se reemplaza completo
            await using var escritor = new StreamWriter(flujo, new UTF8Encoding(true));
            await escritor.WriteAsync(contenido);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new ReglaNegocioException("No se pudo guardar el archivo en ese lugar. Elegí otra carpeta o revisá el pendrive.");
        }

        return archivo.TryGetLocalPath() ?? archivo.Name;
    }

    private async Task<bool> Mostrar(DialogoMensajeWindow ventana)
    {
        var dueno = _ventana();
        if (dueno == null) return false;
        return await ventana.ShowDialog<bool>(dueno);
    }
}
