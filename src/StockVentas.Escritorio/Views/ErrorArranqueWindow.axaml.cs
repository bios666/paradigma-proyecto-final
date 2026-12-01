using Avalonia.Controls;
using Avalonia.Interactivity;
using StockVentas.Escritorio.Soporte;
using StockVentas.Infrastructure.Respaldos;
using StockVentas.Infrastructure.Rutas;

namespace StockVentas.Escritorio.Views;

/// <summary>Se muestra al iniciar si algún archivo de datos falta, está vacío o está dañado.</summary>
public partial class ErrorArranqueWindow : Window
{
    private readonly RutasApp? _rutas;
    private readonly Dialogos? _dialogos;

    public ErrorArranqueWindow() => InitializeComponent();

    public ErrorArranqueWindow(RutasApp rutas, AlmacenamientoException error) : this()
    {
        _rutas = rutas;
        _dialogos = new Dialogos(() => this);
        Mensaje.Text = error.Message;
        Detalle.Text = error.Problemas.Count > 0
            ? string.Join(Environment.NewLine, error.Problemas)
            : "Sin detalle.";
    }

    private async void Restaurar_Click(object? sender, RoutedEventArgs e)
    {
        if (_rutas == null || _dialogos == null) return;

        try
        {
            var respaldos = new ServicioRespaldoZip(_rutas, new RelojSistema());
            var copias = respaldos.Listar();
            if (copias.Count == 0)
            {
                await _dialogos.Error("No hay copias", "Todavía no hay copias de seguridad para restaurar.");
                return;
            }

            var masReciente = copias[0];
            var confirmado = await _dialogos.Confirmar("Restaurar copia",
                $"Se van a reemplazar los datos actuales por la copia del {Formato.Fecha(masReciente.Fecha)}. Antes se guarda una copia de lo que hay ahora. ¿Continuar?",
                "Sí, restaurar", "No", peligro: true);
            if (!confirmado) return;

            respaldos.Restaurar(masReciente.Nombre);
            await _dialogos.Informar("Listo", "La copia se restauró. Cerrá el programa y volvé a abrirlo.");
            Close();
        }
        catch (AlmacenamientoException ex)
        {
            Registro.Error(ex);
            await _dialogos.Error("No se pudo restaurar", ex.Message);
        }
    }

    private void Cerrar_Click(object? sender, RoutedEventArgs e) => Close();
}
