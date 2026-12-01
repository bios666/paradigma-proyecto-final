using StockVentas.Escritorio.Soporte;

namespace StockVentas.Escritorio.ViewModels;

/// <summary>
/// Historial de ventas (administrador): todas las ventas de todas las cajas, con filtros por período,
/// por quién vendió y por estado. Desde acá se puede ver el ticket de cualquier venta.
/// </summary>
public partial class HistorialViewModel : ViewModelBase
{
    private const int Maximo = 200;

    public ObservableCollection<FilaVenta> Filas { get; } = new();
    public ObservableCollection<OpcionVendedor> Vendedores { get; } = new();
    public ObservableCollection<OpcionEstado> Estados { get; } = new();

    [ObservableProperty] private string _desdeTexto = string.Empty;
    [ObservableProperty] private string _hastaTexto = string.Empty;
    [ObservableProperty] private OpcionVendedor? _vendedor;
    [ObservableProperty] private OpcionEstado? _estado;
    [ObservableProperty] private bool _hayVentas;
    [ObservableProperty] private string _resumen = string.Empty;

    public HistorialViewModel(ContextoApp contexto) : base(contexto)
    {
        var comercio = contexto.Servicios.Comercio;
        Vendedores.Add(new OpcionVendedor(null, "Todos"));
        // Todos los que alguna vez vendieron (también los dados de baja) y el administrador.
        foreach (var empleado in comercio.Empleados.OrderBy(e => e.EsAdministrador ? 0 : 1).ThenBy(e => e.Apellido))
            Vendedores.Add(new OpcionVendedor(empleado.Dni, empleado.NombreCompleto + (empleado.Activo ? "" : " (de baja)")));
        Vendedor = Vendedores[0];

        Estados.Add(new OpcionEstado(null, "Todas"));
        Estados.Add(new OpcionEstado(false, "Vigentes"));
        Estados.Add(new OpcionEstado(true, "Canceladas"));
        Estado = Estados[0];

        Buscar();
    }

    private Comercio Comercio => Contexto.Servicios.Comercio;

    [RelayCommand]
    private void Buscar()
    {
        MensajeError = Periodo.Leer(DesdeTexto, HastaTexto, out var desde, out var hasta);
        if (MensajeError != null) return;

        var resultado = Comercio.BuscarVentas(Contexto.Sesion.Usuario,
            new FiltroVentas(desde, hasta, Vendedor?.Dni, Canceladas: Estado?.Canceladas));

        Filas.Clear();
        foreach (var venta in resultado.Ventas.Take(Maximo))
        {
            var vendedor = Comercio.BuscarEmpleado(venta.DniEmpleado)?.NombreCompleto ?? $"DNI {venta.DniEmpleado}";
            Filas.Add(new FilaVenta(venta, false, VerTicket, _ => Task.CompletedTask, vendedor));
        }
        HayVentas = Filas.Count > 0;

        var canceladas = resultado.Ventas.Count(v => v.EstaCancelada);
        Resumen = $"{resultado.Ventas.Count} venta(s), {canceladas} cancelada(s). Total de las vigentes: {Formato.Moneda(resultado.TotalVigente)}." +
                  (resultado.Ventas.Count > Maximo ? $" Se muestran las {Maximo} más nuevas: achicá el período para ver las demás." : "");
    }

    [RelayCommand]
    private void Hoy()
    {
        (DesdeTexto, HastaTexto) = Periodo.Hoy(Comercio.Ahora);
        Buscar();
    }

    [RelayCommand]
    private void EsteMes()
    {
        (DesdeTexto, HastaTexto) = Periodo.EsteMes(Comercio.Ahora);
        Buscar();
    }

    [RelayCommand]
    private void Todo()
    {
        DesdeTexto = HastaTexto = string.Empty;
        Vendedor = Vendedores[0];
        Estado = Estados[0];
        Buscar();
    }

    private async Task VerTicket(FilaVenta fila) => await EjecutarAsync(async () =>
        await Contexto.Dialogos.MostrarTicket(Comercio.TicketVenta(fila.Numero), $"ticket-{fila.Numero:D6}.txt"));
}
