using StockVentas.Escritorio.Soporte;

namespace StockVentas.Escritorio.ViewModels;

/// <summary>
/// Reportes (administrador) de un período: ganancias, productos más y menos vendidos, fallidos, devoluciones,
/// ventas canceladas, productos vencidos sin vender y registro de operaciones.
/// Los datos los calcula el <see cref="Comercio"/>; la pantalla solo los ordena y los muestra.
/// </summary>
public partial class ReportesViewModel : ViewModelBase
{
    private const int CantidadRanking = 10;

    public ObservableCollection<LineaSaldo> Ganancias { get; } = new();
    public ObservableCollection<FilaReporte> MasVendidos { get; } = new();
    public ObservableCollection<FilaReporte> MenosVendidos { get; } = new();
    public ObservableCollection<FilaReporte> Fallidos { get; } = new();
    public ObservableCollection<FilaReporte> Devoluciones { get; } = new();
    public ObservableCollection<FilaReporte> Canceladas { get; } = new();
    public ObservableCollection<FilaReporte> VencidosSinVender { get; } = new();
    public ObservableCollection<FilaBitacora> Bitacora { get; } = new();

    [ObservableProperty] private string _desdeTexto = string.Empty;
    [ObservableProperty] private string _hastaTexto = string.Empty;
    [ObservableProperty] private string _textoGanancia = string.Empty;
    [ObservableProperty] private bool _hayPerdida;

    [ObservableProperty] private string _resumenMasVendidos = string.Empty;
    [ObservableProperty] private string _resumenFallidos = string.Empty;
    [ObservableProperty] private string _resumenDevoluciones = string.Empty;
    [ObservableProperty] private string _resumenCanceladas = string.Empty;
    [ObservableProperty] private string _resumenVencidos = string.Empty;
    [ObservableProperty] private bool _hayBitacora;

    public ReportesViewModel(ContextoApp contexto) : base(contexto)
    {
        (DesdeTexto, HastaTexto) = Periodo.EsteMes(Comercio.Ahora);
        Calcular();
    }

    private Comercio Comercio => Contexto.Servicios.Comercio;

    private string Vendedor(int dni) => Comercio.BuscarEmpleado(dni)?.NombreCompleto ?? $"DNI {dni}";


    [RelayCommand]
    private void Calcular()
    {
        MensajeError = Periodo.Leer(DesdeTexto, HastaTexto, out var desde, out var hasta);
        if (MensajeError != null) return;
        var usuario = Contexto.Sesion.Usuario;
        var inicio = desde ?? DateTime.MinValue;
        var fin = hasta ?? DateTime.MaxValue;

        // ---- Ganancias ----
        var reporte = Comercio.CalcularGanancias(usuario, inicio, fin);
        Ganancias.Clear();
        Ganancias.Add(new LineaSaldo("Ventas (sin recargos)", Formato.Moneda(reporte.Ventas)));
        Ganancias.Add(new LineaSaldo("Costo de lo vendido", "− " + Formato.Moneda(reporte.CostoVentas)));
        Ganancias.Add(new LineaSaldo("Costo de productos vencidos", "− " + Formato.Moneda(reporte.CostoVencidos)));
        HayPerdida = reporte.Ganancia < 0;
        TextoGanancia = reporte.Ganancia < 0
            ? $"Pérdida: {Formato.Moneda(-reporte.Ganancia)}"
            : $"Ganancia: {Formato.Moneda(reporte.Ganancia)}";

        // ---- Más y menos vendidos ----
        var porProducto = Comercio.VentasPorProducto(usuario, inicio, fin);
        MasVendidos.Clear();
        var puesto = 1;
        foreach (var p in porProducto.Where(p => p.Unidades > 0)
                                     .OrderByDescending(p => p.Unidades).ThenByDescending(p => p.Importe).Take(CantidadRanking))
            MasVendidos.Add(new FilaReporte($"{puesto++}. {p.Descripcion}", Formato.Stock(p.Unidades, p.UnidadMedida), Formato.Moneda(p.Importe)));
        ResumenMasVendidos = MasVendidos.Count == 0
            ? "No hubo ventas en el período."
            : $"Importe total vendido: {Formato.Moneda(porProducto.Sum(p => p.Importe))} (sin recargos).";

        MenosVendidos.Clear();
        foreach (var p in porProducto.Where(p => Comercio.BuscarProducto(p.Codigo) != null) // solo los que siguen a la venta
                                     .OrderBy(p => p.Unidades).ThenBy(p => p.Importe).ThenBy(p => p.Descripcion).Take(CantidadRanking))
            MenosVendidos.Add(new FilaReporte(p.Descripcion, p.Unidades == 0 ? "Sin ventas" : Formato.Stock(p.Unidades, p.UnidadMedida), Formato.Moneda(p.Importe)));

        // ---- Productos fallidos ----
        Fallidos.Clear();
        var fallidos = Comercio.ListarFallidos(usuario, desde, hasta);
        foreach (var f in fallidos)
            Fallidos.Add(new FilaReporte($"{f.Descripcion} × {Formato.CantidadCorta(f.Cantidad, f.UnidadMedida)}", $"{Formato.Dia(f.Fecha)} · venta N° {f.NumeroVenta}",
                "costo " + Formato.Moneda(f.CostoUnitario * f.Cantidad)));
        ResumenFallidos = fallidos.Count == 0
            ? "No hubo productos fallidos en el período."
            : $"Cantidad fallida: {Formato.TotalCantidades(fallidos.Select(f => (f.Cantidad, f.UnidadMedida)))} · costo total: {Formato.Moneda(fallidos.Sum(f => f.CostoUnitario * f.Cantidad))}.";

        // ---- Devoluciones y ventas canceladas ----
        var canceladas = Comercio.VentasCanceladas(usuario, inicio, fin);
        Devoluciones.Clear();
        var devueltas = canceladas.Where(v => v.Cancelacion!.Motivo == MotivoCancelacion.Devolucion).ToList();
        foreach (var venta in devueltas)
            foreach (var linea in venta.Productos)
                Devoluciones.Add(new FilaReporte($"{linea.Descripcion} × {Formato.CantidadCorta(linea.Cantidad, linea.UnidadMedida)}",
                    $"{Formato.Dia(venta.Cancelacion!.Fecha)} · venta N° {venta.NumeroVenta} · vendió {Vendedor(venta.DniEmpleado)}",
                    Formato.Moneda(linea.Subtotal)));
        ResumenDevoluciones = devueltas.Count == 0
            ? "No hubo devoluciones en el período."
            : $"{devueltas.Count} devolución(es) · {Formato.TotalCantidades(devueltas.SelectMany(v => v.Productos).Select(l => (l.Cantidad, l.UnidadMedida)))} volvieron al stock · " +
              $"se devolvieron {Formato.Moneda(devueltas.Sum(v => v.Total))}.";

        Canceladas.Clear();
        foreach (var venta in canceladas)
        {
            var c = venta.Cancelacion!;
            Canceladas.Add(new FilaReporte($"Venta N° {venta.NumeroVenta} · {Formato.Nombre(c.Motivo)}",
                $"Cancelada el {Formato.Fecha(c.Fecha)} · vendió {Vendedor(venta.DniEmpleado)} · {Formato.Nombre(venta.MedioPago)}" +
                (c.Nota != null ? $" · Nota: {c.Nota}" : ""),
                Formato.Moneda(venta.Total)));
        }
        ResumenCanceladas = canceladas.Count == 0
            ? "No hubo ventas canceladas en el período."
            : $"{canceladas.Count} venta(s) cancelada(s) por {Formato.Moneda(canceladas.Sum(v => v.Total))}: " +
              string.Join(", ", canceladas.GroupBy(v => v.Cancelacion!.Motivo).OrderBy(g => g.Key)
                                          .Select(g => $"{Formato.Nombre(g.Key).ToLowerInvariant()} {g.Count()}")) + ".";

        // ---- Productos sin vender, ya vencidos (hoy) ----
        VencidosSinVender.Clear();
        var vencidos = Comercio.ProductosVencidosSinVender(usuario);
        foreach (var p in vencidos)
            VencidosSinVender.Add(new FilaReporte(
                $"{p.Descripcion} × {(p.SeVendePorPeso ? Formato.Stock(p.Cantidad, p.UnidadMedida) : Formato.Numero(p.Cantidad))}",
                $"Venció el {Formato.Dia(p.FechaVencimiento!.Value)} · código {p.Codigo}",
                "costo " + Formato.Moneda(p.PrecioCosto * p.Cantidad)));
        ResumenVencidos = vencidos.Count == 0
            ? "No hay productos vencidos en stock."
            : $"{Formato.TotalCantidades(vencidos.Select(p => (p.Cantidad, p.UnidadMedida)))} vencidas sin vender · costo: {Formato.Moneda(vencidos.Sum(p => p.PrecioCosto * p.Cantidad))}.";

        // ---- Registro de operaciones ----
        Bitacora.Clear();
        foreach (var e in Comercio.ConsultarBitacora(usuario, desde, hasta).Take(150))
            Bitacora.Add(new FilaBitacora(Formato.Fecha(e.Fecha), e.Usuario, e.Accion, e.Detalle));
        HayBitacora = Bitacora.Count > 0;
    }

    [RelayCommand]
    private void Hoy()
    {
        (DesdeTexto, HastaTexto) = Periodo.Hoy(Comercio.Ahora);
        Calcular();
    }

    [RelayCommand]
    private void EsteMes()
    {
        (DesdeTexto, HastaTexto) = Periodo.EsteMes(Comercio.Ahora);
        Calcular();
    }

    [RelayCommand]
    private void MesAnterior()
    {
        (DesdeTexto, HastaTexto) = Periodo.MesAnterior(Comercio.Ahora);
        Calcular();
    }
}
