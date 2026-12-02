namespace StockVentas.Core.Modelos;

/// <summary>
/// ENCAPSULAMIENTO: el stock y los precios no se cambian «a mano» desde afuera. Para eso el
/// producto ofrece mensajes (<see cref="Reponer"/>, <see cref="DescontarStock"/>…) que validan
/// antes de modificar su estado. El precio final no se guarda: el objeto lo calcula cuando se lo piden.
/// Lo mismo el precio con promoción y el precio por gramo (de los productos que se venden por kg).
/// </summary>
public class Producto : IBuscable, IMostrable
{
    /// <summary>Código interno único, asignado por el sistema.</summary>
    [JsonInclude] public long Codigo { get; private set; }

    /// <summary>Código de barras opcional (hay productos que no lo tienen).</summary>
    [JsonInclude] public string? CodigoBarras { get; private set; }

    [JsonInclude] public string Descripcion { get; private set; } = string.Empty;
    /// <summary>Marca del producto (opcional: hay productos sin marca).</summary>
    [JsonInclude] public string Marca { get; private set; } = string.Empty;
    [JsonInclude] public string Categoria { get; private set; } = string.Empty;
    [JsonInclude] public string Proveedor { get; private set; } = string.Empty;

    /// <summary>Por unidad o por kg. Los productos guardados antes de que existiera quedan «por unidad».</summary>
    [JsonInclude] public UnidadMedida UnidadMedida { get; private set; } = UnidadMedida.Unidad;

    /// <summary>Stock disponible: unidades (número entero) o kg (con decimales), según la unidad de medida.</summary>
    [JsonInclude] public decimal Cantidad { get; private set; }

    [JsonInclude] public decimal PrecioCosto { get; private set; }

    /// <summary>Porcentaje sobre el costo. Siempre mayor a 0.</summary>
    [JsonInclude] public decimal MargenGanancia { get; private set; }

    /// <summary>Promoción: descuento en % sobre el precio final (0 = sin promoción).</summary>
    [JsonInclude] public decimal PorcentajePromocion { get; private set; }

    /// <summary>Fecha de vencimiento (opcional: hay productos que no vencen).</summary>
    [JsonInclude] public DateTime? FechaVencimiento { get; private set; }

    /// <summary>Con cuántos días de anticipación se quiere el aviso de que va a vencer.</summary>
    [JsonInclude] public int DiasAvisoVencimiento { get; private set; } = ReglasSistema.DiasAvisoVencimientoInicial;

    /// <summary>
    /// Stock mínimo: cuando el stock llega a esta cantidad (o menos) se avisa al administrador (⚠️ Advertencias).
    /// En unidades (número entero) o en kg, según la unidad de medida.
    /// </summary>
    [JsonInclude] public decimal UmbralPocoStock { get; private set; } = ReglasSistema.UmbralPocoStockInicial;
    [JsonInclude] public bool Activo { get; private set; } = true;

    [JsonConstructor]
    private Producto() { }

    internal Producto(long codigo, DatosProducto datos)
    {
        if (datos.CantidadInicial < 0)
            throw new ReglaNegocioException("El stock no puede ser negativo.");
        if (datos.UnidadMedida == UnidadMedida.Unidad && datos.CantidadInicial != decimal.Truncate(datos.CantidadInicial))
            throw new ReglaNegocioException("Un producto que se vende por unidad tiene que tener un stock entero.");
        Modificar(datos);
        Codigo = codigo;
        Cantidad = datos.CantidadInicial;
    }

    // ---- Comportamiento ----

    /// <summary>precioFinal del diagrama = costo × (1 + margen / 100). Por kg, es el precio de un kilo.</summary>
    public decimal PrecioFinal => Calculo.PrecioFinal(PrecioCosto, MargenGanancia);

    public bool TienePromocion => PorcentajePromocion > 0;

    /// <summary>Lo que se cobra: el precio final con el descuento de la promoción, si tiene.</summary>
    public decimal PrecioConPromocion => Calculo.ConDescuento(PrecioFinal, PorcentajePromocion);

    public bool SeVendePorPeso => UnidadMedida == UnidadMedida.Kg;

    /// <summary>Precio de un gramo (productos por kg): precio por kg (con la promoción) / 1000, sin redondear.</summary>
    public decimal PrecioPorGramo => Calculo.PrecioPorGramo(PrecioConPromocion);

    /// <summary>¿Es una cantidad válida para este producto? Por unidad, un entero mayor a 0; por kg, cualquier número mayor a 0.</summary>
    public bool AceptaCantidad(decimal cantidad) =>
        cantidad > 0 && (SeVendePorPeso || cantidad == decimal.Truncate(cantidad));

    public bool TienePocoStock => Cantidad <= UmbralPocoStock;

    /// <summary>
    /// Identifica el aviso de stock de este producto («poco stock» o «sin stock»). Si se queda sin stock es otro aviso:
    /// el administrador lo vuelve a ver como nuevo.
    /// </summary>
    public string ClaveAvisoStock => $"{(Cantidad <= 0 ? "sin-stock" : "poco-stock")}:{Codigo}";

    // ---- Vencimiento: el producto sabe responder sobre su propia fecha ----

    /// <summary>Vencido: ya pasó el día de vencimiento (el mismo día en que vence todavía no está vencido).</summary>
    public bool EstaVencido(DateTime hoy) => FechaVencimiento is { } vence && hoy.Date > vence.Date;

    /// <summary>Por vencer: todavía no venció, pero ya está dentro de los días de aviso.</summary>
    public bool EstaPorVencer(DateTime hoy) =>
        FechaVencimiento is { } vence && !EstaVencido(hoy) && hoy.Date >= vence.Date.AddDays(-DiasAvisoVencimiento);

    /// <summary>
    /// Identifica el aviso de vencimiento de hoy («vencido» o «por vencer», con su fecha). Si el producto pasa de
    /// «por vencer» a «vencido», o cambia la fecha, es otro aviso: el administrador lo vuelve a ver como nuevo.
    /// </summary>
    public string ClaveAvisoVencimiento(DateTime hoy) =>
        $"{(EstaVencido(hoy) ? "vencido" : "por-vencer")}:{Codigo}:{FechaVencimiento:yyyyMMdd}";

    /// <summary>Días que faltan para el vencimiento (0 = vence hoy; negativo = ya venció). Null si no vence.</summary>
    public int? DiasParaVencer(DateTime hoy) => FechaVencimiento is { } vence ? (vence.Date - hoy.Date).Days : null;

    /// <summary>Busca por código, código de barras o texto en descripción, categoría o proveedor (sin acentos).</summary>
    public bool Coincide(string texto)
    {
        var buscado = texto.Trim();
        var normalizado = Cadenas.Normalizar(buscado);
        return (long.TryParse(buscado, out var codigo) && codigo == Codigo) ||
               TieneCodigoBarras(buscado) ||
               Cadenas.Normalizar(Descripcion).Contains(normalizado) ||
               Cadenas.Normalizar(Marca).Contains(normalizado) ||
               Cadenas.Normalizar(Categoria).Contains(normalizado) ||
               Cadenas.Normalizar(Proveedor).Contains(normalizado);
    }

    public string MostrarInfo() =>
        $"{Codigo} - {Descripcion}{(Marca.Length > 0 ? " " + Marca : "")}: {Formato.Precio(PrecioConPromocion, UnidadMedida)} " +
        $"(stock {Formato.Stock(Cantidad, UnidadMedida)})" +
        (FechaVencimiento is { } vence ? $" - vence {Formato.Dia(vence)}" : "");

    // ---- IDENTIDAD: dos productos son el mismo si tienen el mismo código interno ----

    public override bool Equals(object? obj) => obj is Producto otro && otro.Codigo == Codigo;
    public override int GetHashCode() => Codigo.GetHashCode();
    public static bool operator ==(Producto? a, Producto? b) => a is null ? b is null : a.Equals(b);
    public static bool operator !=(Producto? a, Producto? b) => !(a == b);

    public bool TieneCodigoBarras(string? codigoBarras) =>
        CodigoBarras != null && string.Equals(CodigoBarras, codigoBarras?.Trim(), StringComparison.OrdinalIgnoreCase);

    /// <summary>Cambia los datos. El stock solo cambia vendiendo o reponiendo.</summary>
    internal void Modificar(DatosProducto datos)
    {
        // Primero se valida todo; recién después se modifica el estado.
        var descripcion = Validador.TextoObligatorio(datos.Descripcion, "La descripción");
        var categoria = Validador.TextoObligatorio(datos.Categoria, "La categoría");
        var proveedor = Validador.TextoObligatorio(datos.Proveedor, "El proveedor");
        Validador.MontoPositivo(datos.PrecioCosto, "El precio de costo");
        Validador.MontoPositivo(datos.MargenGanancia, "El margen de ganancia");
        if (datos.UmbralPocoStock < 0)
            throw new ReglaNegocioException("El stock mínimo no puede ser negativo.");
        if (datos.UnidadMedida == UnidadMedida.Unidad && datos.UmbralPocoStock != decimal.Truncate(datos.UmbralPocoStock))
            throw new ReglaNegocioException("El stock mínimo de un producto que se vende por unidad tiene que ser un número entero.");
        if (datos.DiasAvisoVencimiento is < 0 or > 3650)
            throw new ReglaNegocioException("Los días de aviso antes del vencimiento tienen que ser entre 0 y 3650.");
        if (datos.UnidadMedida == UnidadMedida.Unidad && Cantidad != decimal.Truncate(Cantidad))
            throw new ReglaNegocioException(
                $"«{Descripcion}» tiene {Formato.Stock(Cantidad, UnidadMedida.Kg)} en stock: para venderlo por unidad, el stock tiene que ser un número entero.");

        Descripcion = descripcion;
        Marca = datos.Marca?.Trim() ?? string.Empty;
        Categoria = Categorias.Unificar(categoria);
        Proveedor = proveedor;
        PrecioCosto = datos.PrecioCosto;
        MargenGanancia = datos.MargenGanancia;
        UmbralPocoStock = datos.UmbralPocoStock;
        CodigoBarras = string.IsNullOrWhiteSpace(datos.CodigoBarras) ? null : datos.CodigoBarras.Trim();
        FechaVencimiento = datos.FechaVencimiento?.Date;
        DiasAvisoVencimiento = datos.DiasAvisoVencimiento;
        UnidadMedida = datos.UnidadMedida;
    }

    /// <summary>
    /// Ingreso de mercadería (re-stock). Si se informa un costo nuevo, el precio final se recalcula (el margen queda igual).
    /// Si se informa una fecha de vencimiento, pasa a ser la de este producto.
    /// </summary>
    internal void Reponer(decimal cantidad, decimal? nuevoCosto, DateTime? nuevaFechaVencimiento = null)
    {
        if (cantidad <= 0) throw new ReglaNegocioException("La cantidad que ingresa debe ser mayor a 0.");
        ValidarCantidad(cantidad);
        if (nuevoCosto.HasValue) Validador.MontoPositivo(nuevoCosto.Value, "El costo nuevo");

        Cantidad += cantidad;
        if (nuevoCosto.HasValue) PrecioCosto = nuevoCosto.Value;
        if (nuevaFechaVencimiento.HasValue) FechaVencimiento = nuevaFechaVencimiento.Value.Date;
    }

    internal void DescontarStock(decimal cantidad)
    {
        ValidarDisponible(cantidad, 0);
        Cantidad -= cantidad;
    }

    /// <summary>Vuelve a sumar stock (cancelación por devolución).</summary>
    internal void DevolverStock(decimal cantidad) => Cantidad += cantidad;

    /// <summary>Baja lógica: deja de aparecer, pero se conserva en las ventas anteriores.</summary>
    internal void DarDeBaja() => Activo = false;

    /// <summary>Si su categoría es una de la lista escrita de otra forma, la cambia por la de la lista. Devuelve la anterior.</summary>
    internal string? UnificarCategoria()
    {
        var unificada = Categorias.Unificar(Categoria);
        if (unificada == Categoria) return null;
        var anterior = Categoria;
        Categoria = unificada;
        return anterior;
    }

    // ---- Precios y promociones ----

    /// <summary>Pone (o cambia) la promoción. Con 0 se quita.</summary>
    internal void AplicarPromocion(decimal porcentaje)
    {
        if (porcentaje is < 0 or >= 100)
            throw new ReglaNegocioException("El descuento tiene que ser un porcentaje de 0 a 99.");
        PorcentajePromocion = porcentaje;
    }

    /// <summary>Cómo quedaría el precio final con un ajuste en % (positivo sube, negativo baja).</summary>
    public decimal PrecioAjustado(decimal porcentaje) => Calculo.Ajustar(PrecioFinal, porcentaje);

    /// <summary>¿El ajuste deja el precio por encima del costo? Si no, no habría ganancia.</summary>
    public bool AdmiteAjuste(decimal porcentaje) => PrecioAjustado(porcentaje) > PrecioCosto;

    /// <summary>Cambia el precio final en un %; el costo queda igual y se recalcula el margen.</summary>
    internal void AjustarPrecio(decimal porcentaje)
    {
        if (!AdmiteAjuste(porcentaje))
            throw new ReglaNegocioException($"Con ese ajuste, «{Descripcion}» quedaría a un precio menor o igual a su costo.");
        MargenGanancia = Calculo.MargenPara(PrecioCosto, PrecioAjustado(porcentaje));
    }

    /// <summary>Verifica que se puedan llevar «cantidad» más, además de lo que ya se reservó en la venta.</summary>
    public void ValidarDisponible(decimal cantidad, decimal yaReservado)
    {
        if (!Activo)
            throw new ReglaNegocioException($"El producto «{Descripcion}» ya no está disponible.");
        if (cantidad <= 0)
            throw new ReglaNegocioException("La cantidad debe ser mayor a 0.");
        ValidarCantidad(cantidad);

        var disponible = Cantidad - yaReservado;
        if (cantidad > disponible)
            throw new ReglaNegocioException(Validador.MensajeStockInsuficiente(Descripcion, Math.Max(0, disponible), UnidadMedida));
    }

    private void ValidarCantidad(decimal cantidad)
    {
        if (!AceptaCantidad(cantidad))
            throw new ReglaNegocioException($"«{Descripcion}» se vende por unidad: la cantidad tiene que ser un número entero.");
    }
}
