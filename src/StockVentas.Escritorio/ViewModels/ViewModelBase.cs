using StockVentas.Escritorio.Soporte;

namespace StockVentas.Escritorio.ViewModels;

public abstract partial class ViewModelBase : ObservableObject
{
    protected ContextoApp Contexto { get; }

    /// <summary>Mensaje de error que se muestra dentro de la pantalla (en rojo).</summary>
    [ObservableProperty]
    private string? _mensajeError;

    [ObservableProperty]
    private bool _ocupado;

    protected ViewModelBase(ContextoApp contexto)
    {
        Contexto = contexto;
    }

    /// <summary>
    /// Ejecuta una acción mostrando los errores en un cuadro de diálogo con lenguaje claro.
    /// Los errores técnicos inesperados se guardan en errores.log.
    /// </summary>
    protected async Task EjecutarAsync(Func<Task> accion)
    {
        try
        {
            await accion();
        }
        catch (ReglaNegocioException ex)
        {
            await Contexto.Dialogos.Error("No se pudo completar", ex.Message);
        }
        catch (AlmacenamientoException ex)
        {
            Registro.Error(ex);
            await Contexto.Dialogos.Error("Problema con los archivos", ex.Message);
        }
        catch (Exception ex)
        {
            Registro.Error(ex);
            await Contexto.Dialogos.Error("Ocurrió un error",
                "Algo salió mal y la operación no se completó. Probá de nuevo; si se repite, avisá al administrador. El detalle quedó guardado en el archivo errores.log.");
        }
    }
}
