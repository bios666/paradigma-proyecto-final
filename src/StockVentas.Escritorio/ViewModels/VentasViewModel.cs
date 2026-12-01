using StockVentas.Escritorio.Soporte;

namespace StockVentas.Escritorio.ViewModels;

/// <summary>
/// «Mis ventas» (empleado): las ventas que hizo, con su ticket. Las de su caja abierta se pueden cancelar
/// como devolución, fallido o vencido; el <see cref="Comercio"/> aplica las reglas de cada motivo.
/// </summary>
public enum ModoVentas
{
    /// <summary>Todas las ventas, con «Cancelar» en las que se puede.</summary>
    Todas,
    /// <summary>Pestaña «Historial de Ventas»: solo ver (y el ticket).</summary>
    Historial,
    /// <summary>Pestaña «Cancelar Venta»: solo las ventas que se pueden cancelar.</summary>
    Cancelar
}

public partial class VentasViewModel : ViewModelBase
{
    private readonly ModoVentas _modo;

    public string Titulo { get; }
    public string TextoVacio { get; }

    private int? _numeroACancelar;
    private string _fechaACancelar = string.Empty;

    public ObservableCollection<FilaVenta> Filas { get; } = new();
    public ObservableCollection<OpcionMotivo> Motivos { get; } = new();

    [ObservableProperty] private bool _hayVentas;
    [ObservableProperty] private string? _mensajeOk;

    // Panel de cancelación
    [ObservableProperty] private bool _cancelando;
    [ObservableProperty] private string _tituloCancelacion = string.Empty;
    [ObservableProperty] private OpcionMotivo? _motivo;
    [ObservableProperty] private string _nota = string.Empty;

    public VentasViewModel(ContextoApp contexto, ModoVentas modo = ModoVentas.Todas) : base(contexto)
    {
        _modo = modo;
        Titulo = modo switch
        {
            ModoVentas.Historial => "Historial de ventas",
            ModoVentas.Cancelar => "Elegí la venta que querés cancelar",
            _ => "Ventas realizadas"
        };
        TextoVacio = modo == ModoVentas.Cancelar
            ? "No hay ventas para cancelar: solo se pueden cancelar las ventas de tu caja abierta."
            : "Todavía no hiciste ventas.";
        Motivos.Add(new(MotivoCancelacion.Devolucion, "Devolución",
            "El cliente devuelve el producto: vuelve al stock y se resta de tu caja."));
        Motivos.Add(new(MotivoCancelacion.Fallido, "Fallido",
            "El producto salió fallado: no vuelve al stock, se resta de tu caja y queda en la lista de fallidos."));
        Motivos.Add(new(MotivoCancelacion.Vencido, "Vencido",
            "El producto está vencido: no vuelve al stock, se resta de tu caja y su costo se resta de las ganancias."));
        Motivo = Motivos[0];
        Actualizar();
    }

    private Comercio Comercio => Contexto.Servicios.Comercio;

    private void Actualizar()
    {
        var usuario = Contexto.Sesion.Usuario!;
        var cajaAbierta = Comercio.CajaAbiertaDe(usuario.Dni);
        var ventas = Comercio.BuscarVentas(usuario, new FiltroVentas(DniEmpleado: usuario.Dni)).Ventas;

        Filas.Clear();
        foreach (var venta in ventas.Take(100))
        {
            var sePuede = cajaAbierta != null && cajaAbierta.Numero == venta.NumeroCaja && !venta.EstaCancelada;
            if (_modo == ModoVentas.Cancelar && !sePuede) continue;
            Filas.Add(new FilaVenta(venta, sePuede && _modo != ModoVentas.Historial, VerTicket, Pedir));
        }
        HayVentas = Filas.Count > 0;
    }

    private async Task VerTicket(FilaVenta fila) => await EjecutarAsync(async () =>
    {
        var ticket = Comercio.TicketVenta(fila.Numero);
        await Contexto.Dialogos.MostrarTicket(ticket, $"ticket-{fila.Numero:D6}.txt");
    });

    private Task Pedir(FilaVenta fila)
    {
        MensajeError = MensajeOk = null;
        _numeroACancelar = fila.Numero;
        _fechaACancelar = fila.Titulo;
        TituloCancelacion = $"Cancelar la venta del {fila.Titulo} ({fila.Detalle})";
        Motivo = Motivos[0];
        Nota = string.Empty;
        Cancelando = true;
        return Task.CompletedTask;
    }

    [RelayCommand]
    private void NoCancelar()
    {
        Cancelando = false;
        _numeroACancelar = null;
    }

    [RelayCommand]
    private async Task ConfirmarCancelacionAsync() => await EjecutarAsync(async () =>
    {
        MensajeError = MensajeOk = null;
        if (_numeroACancelar is not { } numero || Motivo == null) return;

        var confirmado = await Contexto.Dialogos.Confirmar("Cancelar la venta",
            $"¿Seguro que querés cancelar la venta del {_fechaACancelar} como «{Motivo.Nombre}»? Esto no se puede deshacer.",
            "Sí, cancelar", "No", peligro: true);
        if (!confirmado) return;

        var usuario = Contexto.Sesion.Usuario;
        var motivo = Motivo.Motivo;
        var nota = string.IsNullOrWhiteSpace(Nota) ? null : Nota;
        var resultado = Contexto.Servicios.Ejecutar(c => c.CancelarVenta(usuario, numero, motivo, nota));

        Cancelando = false;
        _numeroACancelar = null;
        MensajeOk = $"La venta del {_fechaACancelar} se canceló como «{Formato.Nombre(motivo)}»." +
                    (resultado.Aviso != null ? " " + resultado.Aviso : string.Empty);
        Actualizar();
    });
}
