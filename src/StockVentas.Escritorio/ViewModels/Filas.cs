using StockVentas.Escritorio.Soporte;

namespace StockVentas.Escritorio.ViewModels;

// Filas de las listas de las pantallas. Cada una guarda texto ya formateado y, si tiene botones,
// le avisa a su pantalla (con una función) qué se pidió.

public sealed record LineaSaldo(string Etiqueta, string Valor);
public sealed record OpcionMedio(MedioPago Medio, string Nombre);
public sealed record FilaCliente(int Dni, string Nombre, string DeudaTexto);

/// <summary>Un producto en los resultados de la búsqueda de una venta.</summary>
public partial class FilaProducto : ObservableObject
{
    private readonly Func<FilaProducto, Task> _agregar;

    public long Codigo { get; }
    public string Descripcion { get; }
    public string Detalle { get; }
    public string StockTexto { get; }
    public bool PocoStock { get; }

    /// <summary>Solo se puede agregar a la venta si hay stock.</summary>
    public bool HayStock { get; }

    public FilaProducto(Producto producto, Func<FilaProducto, Task> agregar)
    {
        _agregar = agregar;
        Codigo = producto.Codigo;
        Descripcion = producto.Descripcion;
        Detalle = $"Código {producto.Codigo} · {(producto.Marca.Length > 0 ? producto.Marca + " · " : "")}" +
                  Formato.Precio(producto.PrecioConPromocion, producto.UnidadMedida) +
                  (producto.TienePromocion ? $" (promo -{Formato.Porcentaje(producto.PorcentajePromocion)})" : "");
        HayStock = producto.Cantidad > 0;
        StockTexto = producto.Cantidad <= 0
            ? "Sin stock: no se puede vender"
            : producto.Cantidad == 1 && !producto.SeVendePorPeso ? "Queda 1 unidad"
            : $"Stock: {Formato.Stock(producto.Cantidad, producto.UnidadMedida)}";
        PocoStock = producto.TienePocoStock;
    }

    [RelayCommand(CanExecute = nameof(HayStock))]
    private Task Agregar() => _agregar(this);
}

/// <summary>Una línea del carrito de la venta.</summary>
public partial class FilaCarrito : ObservableObject
{
    private readonly Func<FilaCarrito, Task> _mas;
    private readonly Func<FilaCarrito, Task> _quitar;

    public long Codigo { get; }
    public string Descripcion { get; }

    /// <summary>La cantidad con su unidad: «3 u» o «250 gr».</summary>
    public string CantidadTexto { get; }
    public decimal CantidadNumero { get; }
    public string PrecioTexto { get; }
    public string SubtotalTexto { get; }

    /// <summary>«+1» solo tiene sentido por unidad (a los productos por peso no se les suma un gramo).</summary>
    public bool PuedeSumarUno { get; }

    public FilaCarrito(LineaVenta linea, Func<FilaCarrito, Task> mas, Func<FilaCarrito, Task> quitar)
    {
        _mas = mas;
        _quitar = quitar;
        Codigo = linea.CodigoProducto;
        Descripcion = linea.Descripcion + (linea.PorcentajePromocion > 0 ? $" (promo -{Formato.Porcentaje(linea.PorcentajePromocion)})" : "");
        CantidadTexto = linea.CantidadTexto;
        CantidadNumero = linea.Cantidad;
        PrecioTexto = linea.PrecioUnitarioTexto;
        SubtotalTexto = Formato.Moneda(linea.Subtotal);
        PuedeSumarUno = linea.UnidadMedida == UnidadMedida.Unidad;
    }

    [RelayCommand]
    private Task Mas() => _mas(this);

    [RelayCommand]
    private Task Quitar() => _quitar(this);
}

/// <summary>Un empleado en la pantalla «Empleados».</summary>
public partial class FilaEmpleado : ObservableObject
{
    private readonly Func<FilaEmpleado, Task> _baja;
    private readonly Func<FilaEmpleado, Task> _editar;

    public int Dni { get; }
    public string Nombre { get; }
    public string Detalle { get; }

    public FilaEmpleado(Empleado empleado, bool cajaAbierta, Func<FilaEmpleado, Task> baja, Func<FilaEmpleado, Task> editar)
    {
        _baja = baja;
        _editar = editar;
        Dni = empleado.Dni;
        Nombre = empleado.NombreCompleto;
        Detalle = $"DNI {empleado.Dni} · Usuario: {empleado.Usuario}" + (cajaAbierta ? " · Caja abierta" : string.Empty);
    }

    [RelayCommand]
    private Task DarDeBaja() => _baja(this);

    [RelayCommand]
    private Task Editar() => _editar(this);
}

/// <summary>Un renglón de «Productos → Listado».</summary>
public sealed class FilaProductoListado
{
    public long Codigo { get; }
    public string Descripcion { get; }
    public string Categoria { get; }
    public string PrecioVenta { get; }
    public string Promocion { get; }
    public string PrecioCosto { get; }
    public string CantidadDisponible { get; }
    public bool PocoStock { get; }

    /// <summary>Código de barras (o el código interno si no tiene).</summary>
    public string CodigoTexto { get; }

    /// <summary>Vencido o por vencer: se muestra en rojo.</summary>
    public bool AvisoVencimiento { get; }
    public string TextoVencimiento { get; }

    public FilaProductoListado(Producto producto, DateTime hoy)
    {
        Codigo = producto.Codigo;
        Descripcion = producto.Descripcion + (producto.Marca.Length > 0 ? " · " + producto.Marca : "");
        Categoria = producto.Categoria;
        PrecioVenta = Formato.Precio(producto.PrecioFinal, producto.UnidadMedida);
        Promocion = producto.TienePromocion
            ? $"Promo -{Formato.Porcentaje(producto.PorcentajePromocion)}: {Formato.Precio(producto.PrecioConPromocion, producto.UnidadMedida)}"
            : string.Empty;
        PrecioCosto = Formato.Precio(producto.PrecioCosto, producto.UnidadMedida);
        CantidadDisponible = Formato.Stock(producto.Cantidad, producto.UnidadMedida);
        PocoStock = producto.TienePocoStock;
        CodigoTexto = producto.CodigoBarras ?? producto.Codigo.ToString();
        AvisoVencimiento = producto.EstaVencido(hoy) || producto.EstaPorVencer(hoy);
        TextoVencimiento = producto.FechaVencimiento is not { } vence ? string.Empty
            : producto.EstaVencido(hoy) ? $"VENCIDO el {Formato.Dia(vence)}"
            : $"Vence {Formato.Dia(vence)} (aviso {producto.DiasAvisoVencimiento} días antes)";
    }
}

/// <summary>Un producto encontrado con el buscador, para elegirlo (dar de baja, modificar o reponer).</summary>
public partial class FilaElegirProducto : ObservableObject
{
    private readonly Func<FilaElegirProducto, Task> _elegir;

    public long Codigo { get; }
    public string Descripcion { get; }
    public string Detalle { get; }

    public FilaElegirProducto(Producto producto, Func<FilaElegirProducto, Task> elegir)
    {
        _elegir = elegir;
        Codigo = producto.Codigo;
        Descripcion = producto.Descripcion + (producto.Marca.Length > 0 ? " · " + producto.Marca : "");
        Detalle = $"{(producto.CodigoBarras != null ? "Código de barras " + producto.CodigoBarras : "Código " + producto.Codigo)} · " +
                  $"{producto.Categoria} · stock {Formato.Stock(producto.Cantidad, producto.UnidadMedida)}";
    }

    [RelayCommand]
    private Task Elegir() => _elegir(this);
}

/// <summary>Un renglón de «Precios y promociones».</summary>
public sealed record FilaPrecio(long Codigo, string CodigoTexto, string Nombre, string Categoria, string Precio,
    string Promo, string PrecioFinal, bool TienePromocion, decimal PorcentajePromocion)
{
    public static FilaPrecio De(Producto p) => new(
        p.Codigo, p.CodigoBarras ?? p.Codigo.ToString(), p.Descripcion, p.Categoria,
        Formato.Precio(p.PrecioFinal, p.UnidadMedida),
        p.TienePromocion ? Formato.Porcentaje(p.PorcentajePromocion) : "0",
        Formato.Precio(p.PrecioConPromocion, p.UnidadMedida), p.TienePromocion, p.PorcentajePromocion);
}

/// <summary>Una salida de dinero (retiro de efectivo de la caja).</summary>
public sealed record FilaSalida(string Fecha, string Monto, string Motivo)
{
    public static FilaSalida De(SalidaCaja salida) =>
        new(Formato.Fecha(salida.Fecha), Formato.Moneda(salida.Monto), salida.Motivo);
}

/// <summary>Opción del selector «Unidad de medida».</summary>
public sealed record OpcionUnidad(UnidadMedida Unidad, string Nombre);

/// <summary>Una caja ya cerrada en la pantalla «Cajas» (el administrador la puede corregir).</summary>
public partial class FilaCajaCerrada : ObservableObject
{
    private readonly Func<FilaCajaCerrada, Task> _corregir;

    public int Numero { get; }
    public string Titulo { get; }
    public string Fechas { get; }
    public string Montos { get; }
    public bool HayDiferencia { get; }
    public decimal MontoInicial { get; }
    public decimal EfectivoContado { get; }

    /// <summary>Salidas de dinero que registró el empleado en esa caja (monto y motivo).</summary>
    public IReadOnlyList<FilaSalida> Salidas { get; }
    public bool HaySalidas => Salidas.Count > 0;

    /// <summary>«la caja de Juancho Peralta del 24/11/2026 18:42» (para los mensajes, sin número de caja).</summary>
    public string Descripcion { get; }

    /// <summary>La última corrección: qué monto se corrigió y cómo quedó, y el motivo (cada corrección nueva la reemplaza).</summary>
    public string Correccion { get; }
    public bool HayCorreccion => Correccion.Length > 0;

    public FilaCajaCerrada(Caja caja, string empleado, Func<FilaCajaCerrada, Task> corregir)
    {
        _corregir = corregir;
        Numero = caja.Numero;
        MontoInicial = caja.MontoInicial;
        EfectivoContado = caja.EfectivoContado ?? 0;
        // Como en las ventas: la fecha y la hora, sin el número de caja.
        Titulo = Formato.Fecha(caja.FechaApertura);
        Fechas = $"{empleado} · cerrada el {Formato.Fecha(caja.FechaCierre!.Value)}";
        Descripcion = $"la caja de {empleado} del {Formato.Fecha(caja.FechaApertura)}";
        Correccion = caja.MotivoCorreccion is { } motivoCorreccion
            ? $"Corregida el {Formato.Fecha(caja.FechaCorreccion ?? caja.FechaCierre.Value)}." +
              (DetalleCorreccion(caja) is { Length: > 0 } detalle ? "\n" + detalle : "") +
              $"\nMotivo: {motivoCorreccion}"
            : string.Empty;
        var diferencia = caja.Diferencia ?? 0;
        HayDiferencia = diferencia != 0;
        Salidas = caja.Salidas.OrderBy(s => s.Fecha).Select(FilaSalida.De).ToList();
        var retirado = caja.Salidas.Sum(s => s.Monto);
        Montos = $"Inicial {Formato.Moneda(caja.MontoInicial)} · " +
                 (retirado > 0 ? $"Salidas {Formato.Moneda(retirado)} · " : "") +
                 $"Esperado {Formato.Moneda(caja.SaldoEsperado ?? 0)} · " +
                 $"Contado {Formato.Moneda(EfectivoContado)} · " +
                 (diferencia == 0 ? "Sin diferencia" : diferencia > 0 ? $"Sobran {Formato.Moneda(diferencia)}" : $"Faltan {Formato.Moneda(-diferencia)}");
    }

    [RelayCommand]
    private Task Corregir() => _corregir(this);

    /// <summary>
    /// Qué montos cambió la última corrección: «Efectivo contado: antes $ 14.000,00 → ahora $ 14.298,00».
    /// Vacío si la caja se corrigió con una versión anterior (no guardaba los montos de antes).
    /// </summary>
    public static string DetalleCorreccion(Caja caja)
    {
        if (caja.MontoInicialAntesCorreccion is not { } inicialAntes) return string.Empty;
        var cambios = new List<string>();
        if (caja.EfectivoContadoAntesCorreccion is { } contadoAntes && contadoAntes != caja.EfectivoContado)
            cambios.Add($"Efectivo contado: antes {Formato.Moneda(contadoAntes)} → ahora {Formato.Moneda(caja.EfectivoContado ?? 0)}");
        if (inicialAntes != caja.MontoInicial)
            cambios.Add($"Monto inicial: antes {Formato.Moneda(inicialAntes)} → ahora {Formato.Moneda(caja.MontoInicial)}");
        return cambios.Count == 0 ? "Los montos quedaron iguales." : string.Join(". ", cambios) + ".";
    }
}

/// <summary>Una copia de seguridad en «Configuración».</summary>
public partial class FilaCopia : ObservableObject
{
    private readonly Func<FilaCopia, Task> _restaurar;

    public string Nombre { get; }
    public string Titulo { get; }
    public string Detalle { get; }

    public FilaCopia(InfoRespaldo copia, Func<FilaCopia, Task> restaurar)
    {
        _restaurar = restaurar;
        Nombre = copia.Nombre;
        Titulo = DescribirMotivo(copia.Nombre);
        Detalle = $"{Formato.Fecha(copia.Fecha)} · {Math.Max(1, copia.TamanoBytes / 1024)} KB";
    }

    [RelayCommand]
    private Task Restaurar() => _restaurar(this);

    /// <summary>Convierte «20261121-183000-antes-de-cerrar-caja.zip» en «Antes de cerrar caja».</summary>
    public static string DescribirMotivo(string nombreArchivo)
    {
        var sinExtension = Path.GetFileNameWithoutExtension(nombreArchivo);
        var partes = sinExtension.Split('-', 3);
        var motivo = partes.Length == 3 ? partes[2] : sinExtension;

        if (motivo.StartsWith("automatico", StringComparison.Ordinal)) return "Copia automática del día";
        if (motivo.StartsWith("turno-", StringComparison.Ordinal)) return $"Copia hecha a mano ({motivo["turno-".Length..]})";
        if (motivo.StartsWith("antes-de-cancelar-venta-", StringComparison.Ordinal))
            return $"Antes de cancelar la venta N° {motivo["antes-de-cancelar-venta-".Length..].Split('-')[0]}";

        var texto = motivo.Replace('-', ' ');
        return texto.Length == 0 ? "Copia" : char.ToUpper(texto[0]) + texto[1..];
    }
}

/// <summary>Un renglón de los reportes: qué, un detalle y un monto a la derecha.</summary>
public sealed record FilaReporte(string Titulo, string Detalle, string Valor);

public sealed record FilaBitacora(string Fecha, string Usuario, string Accion, string Detalle);
public sealed record OpcionVendedor(int? Dni, string Nombre);
public sealed record OpcionEstado(bool? Canceladas, string Nombre);

/// <summary>Un cliente en la lista de «Clientes».</summary>
public partial class FilaClienteCuenta : ObservableObject
{
    private readonly Func<FilaClienteCuenta, Task> _ver;

    public int Dni { get; }
    public string Nombre { get; }
    public string Detalle { get; }
    public bool TieneDeuda { get; }

    public FilaClienteCuenta(Cliente cliente, Func<FilaClienteCuenta, Task> ver)
    {
        _ver = ver;
        Dni = cliente.Dni;
        Nombre = cliente.NombreCompleto;
        TieneDeuda = cliente.Deuda > 0;
        Detalle = $"DNI {cliente.Dni} · " + (TieneDeuda ? $"Debe {Formato.Moneda(cliente.Deuda)}" : "Sin deuda");
    }

    [RelayCommand]
    private Task Ver() => _ver(this);
}

/// <summary>Un renglón de la cuenta corriente de un cliente.</summary>
public partial class FilaMovimiento : ObservableObject
{
    private readonly Func<FilaMovimiento, Task>? _anular;

    public int Id { get; }
    public string Fecha { get; }
    public string Descripcion { get; }
    public string MontoTexto { get; }
    public bool SumaDeuda { get; }
    public bool Anulado { get; }
    public bool SePuedeAnular { get; }

    public FilaMovimiento(MovimientoCuenta movimiento, bool puedeAnular, Func<FilaMovimiento, Task>? anular)
    {
        _anular = anular;
        Id = movimiento.Id;
        Fecha = Formato.Fecha(movimiento.Fecha);
        SumaDeuda = movimiento.SumaDeuda;
        Anulado = movimiento.Anulado;
        MontoTexto = (movimiento.SumaDeuda ? "+ " : "− ") + Formato.Moneda(movimiento.Monto);
        Descripcion = movimiento.Anulado
            ? $"{movimiento.Descripcion} (anulada: {movimiento.MotivoAnulacion})"
            : movimiento.Descripcion;
        SePuedeAnular = puedeAnular && movimiento.Tipo == TipoMovimiento.CompraManual && !movimiento.Anulado;
    }

    [RelayCommand]
    private Task Anular() => _anular == null ? Task.CompletedTask : _anular(this);
}

/// <summary>Una venta en «Mis ventas».</summary>
public partial class FilaVenta : ObservableObject
{
    private readonly Func<FilaVenta, Task> _ticket;
    private readonly Func<FilaVenta, Task> _cancelar;

    public int Numero { get; }
    public string Titulo { get; }
    public string Detalle { get; }
    public string Estado { get; }
    public bool EstaCancelada { get; }
    public bool SePuedeCancelar { get; }

    /// <summary>Las ventas en cuenta corriente no tienen comprobante de pago: no se muestra «Ver ticket».</summary>
    public bool TieneTicket { get; }

    public FilaVenta(Venta venta, bool sePuedeCancelar, Func<FilaVenta, Task> ticket, Func<FilaVenta, Task> cancelar,
        string? vendedor = null)
    {
        _ticket = ticket;
        _cancelar = cancelar;
        Numero = venta.NumeroVenta;
        Titulo = Formato.Fecha(venta.FechaVenta); // solo la fecha y la hora, sin el número de venta
        var cantidades = Formato.TotalCantidades(venta.Productos.Select(l => (l.Cantidad, l.UnidadMedida)));
        Detalle = (vendedor != null ? vendedor + " · " : "") +
                  $"{Formato.Nombre(venta.MedioPago)} · {cantidades} · {Formato.Moneda(venta.Total)}";
        EstaCancelada = venta.EstaCancelada;
        Estado = venta.Cancelacion is { } c ? $"Cancelada ({Formato.Nombre(c.Motivo)})" : string.Empty;
        SePuedeCancelar = sePuedeCancelar && !venta.EstaCancelada;
        TieneTicket = venta.TieneComprobante;
    }

    [RelayCommand]
    private Task VerTicket() => TieneTicket ? _ticket(this) : Task.CompletedTask;

    [RelayCommand]
    private Task Cancelar() => _cancelar(this);
}

public sealed record OpcionMotivo(MotivoCancelacion Motivo, string Nombre, string Explicacion);
