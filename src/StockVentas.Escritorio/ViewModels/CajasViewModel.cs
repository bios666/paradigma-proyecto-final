using StockVentas.Escritorio.Soporte;

namespace StockVentas.Escritorio.ViewModels;

/// <summary>
/// «Historial de cajas» (administrador): las cajas que cerraron los empleados. Si al cerrar se escribió mal
/// un monto, el administrador la corrige con un motivo (queda en el registro de operaciones).
/// Cada empleado abre y cierra su propia caja: el administrador no las abre ni las cierra.
/// </summary>
public partial class CajasViewModel : ViewModelBase
{
    public ObservableCollection<FilaCajaCerrada> Cerradas { get; } = new();

    [ObservableProperty] private bool _hayCerradas;

    // Corrección de una caja cerrada
    private int? _numeroCorrigiendo;
    private string _descripcionCorrigiendo = string.Empty;
    [ObservableProperty] private bool _corrigiendo;
    [ObservableProperty] private string _tituloCorreccion = string.Empty;
    [ObservableProperty] private string _corregirInicialTexto = string.Empty;
    [ObservableProperty] private string _corregirContadoTexto = string.Empty;
    [ObservableProperty] private string _motivoCorreccion = string.Empty;
    [ObservableProperty] private string? _errorCorreccion;
    [ObservableProperty] private string? _mensajeOk;

    public CajasViewModel(ContextoApp contexto) : base(contexto)
    {
        Actualizar();
    }

    [RelayCommand]
    private void Actualizar()
    {
        var comercio = Contexto.Servicios.Comercio;
        Cerradas.Clear();
        foreach (var caja in comercio.Cajas.Where(c => !c.EstaAbierta).OrderByDescending(c => c.FechaCierre).Take(30))
            Cerradas.Add(new FilaCajaCerrada(caja,
                comercio.BuscarEmpleado(caja.DniEmpleado)?.NombreCompleto ?? $"DNI {caja.DniEmpleado}", Corregir));
        HayCerradas = Cerradas.Count > 0;
    }

    private Task Corregir(FilaCajaCerrada fila)
    {
        MensajeOk = null;
        ErrorCorreccion = null;
        _numeroCorrigiendo = fila.Numero;
        _descripcionCorrigiendo = fila.Descripcion;
        TituloCorreccion = $"Corregir {fila.Descripcion}";
        CorregirInicialTexto = Formato.NumeroEditable(fila.MontoInicial);
        CorregirContadoTexto = Formato.NumeroEditable(fila.EfectivoContado);
        MotivoCorreccion = string.Empty;
        Corrigiendo = true;
        return Task.CompletedTask;
    }

    [RelayCommand]
    private void CancelarCorreccion()
    {
        Corrigiendo = false;
        _numeroCorrigiendo = null;
        ErrorCorreccion = null;
    }

    [RelayCommand]
    private async Task GuardarCorreccionAsync() => await EjecutarAsync(async () =>
    {
        ErrorCorreccion = null;
        if (_numeroCorrigiendo is not { } numero) return;
        if (!Entradas.TryMonto(CorregirInicialTexto, out var inicial))
        {
            ErrorCorreccion = "Escribí el monto inicial con números (por ejemplo 5000).";
            return;
        }
        if (!Entradas.TryMonto(CorregirContadoTexto, out var contado))
        {
            ErrorCorreccion = "Escribí el efectivo contado con números (por ejemplo 12500).";
            return;
        }
        if (string.IsNullOrWhiteSpace(MotivoCorreccion))
        {
            ErrorCorreccion = "Escribí el motivo de la corrección (queda en el registro de operaciones).";
            return;
        }

        var admin = Contexto.Sesion.Usuario;
        var motivo = MotivoCorreccion;
        var caja = Contexto.Servicios.Ejecutar(c => c.ModificarCaja(admin, numero, inicial, contado, motivo));

        var diferencia = caja.Diferencia ?? 0;
        var descripcion = _descripcionCorrigiendo;
        MensajeOk = $"Se corrigió {descripcion}. {FilaCajaCerrada.DetalleCorreccion(caja)} " +
                    (diferencia == 0 ? "Ahora no hay diferencia."
                     : diferencia > 0 ? $"Ahora sobran {Formato.Moneda(diferencia)}." : $"Ahora faltan {Formato.Moneda(-diferencia)}.");
        CancelarCorreccion();
        Actualizar();
        await Task.CompletedTask;
    });
}
