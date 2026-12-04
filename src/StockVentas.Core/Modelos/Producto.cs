namespace StockVentas.Core.Modelos;

/// <summary>
/// POLIMORFISMO: implementa IBuscable e IMostrable y responde Coincide() y MostrarInfo() a su manera,
/// igual que Persona, aunque no tengan relación de herencia.
/// </summary>
public class Producto : IBuscable, IMostrable
{
    [JsonInclude] public long Codigo { get; private set; }

    [JsonInclude] public string? CodigoBarras { get; private set; }

    [JsonInclude] public string Descripcion { get; private set; } = string.Empty;
    [JsonInclude] public string Marca { get; private set; } = string.Empty;
    [JsonInclude] public string Categoria { get; private set; } = string.Empty;
    [JsonInclude] public string Proveedor { get; private set; } = string.Empty;

    [JsonInclude] public UnidadMedida UnidadMedida { get; private set; } = UnidadMedida.Unidad;

    [JsonInclude] public decimal Cantidad { get; private set; }

    [JsonInclude] public decimal PrecioCosto { get; private set; }

    [JsonInclude] public decimal MargenGanancia { get; private set; }

    [JsonInclude] public decimal PorcentajePromocion { get; private set; }

    [JsonInclude] public DateTime? FechaVencimiento { get; private set; }

    [JsonInclude] public int DiasAvisoVencimiento { get; private set; } = ReglasSistema.DiasAvisoVencimientoInicial;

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

    public decimal PrecioFinal => Calculo.PrecioFinal(PrecioCosto, MargenGanancia);

    public bool TienePromocion => PorcentajePromocion > 0;

    public decimal PrecioConPromocion => Calculo.ConDescuento(PrecioFinal, PorcentajePromocion);

    public bool SeVendePorPeso => UnidadMedida == UnidadMedida.Kg;

    public decimal PrecioPorGramo => Calculo.PrecioPorGramo(PrecioConPromocion);

    public bool AceptaCantidad(decimal cantidad) =>
        cantidad > 0 && (SeVendePorPeso || cantidad == decimal.Truncate(cantidad));

    public bool TienePocoStock => Cantidad <= UmbralPocoStock;

    public string ClaveAvisoStock => $"{(Cantidad <= 0 ? "sin-stock" : "poco-stock")}:{Codigo}";

    public bool EstaVencido(DateTime hoy) => FechaVencimiento is { } vence && hoy.Date > vence.Date;

    public bool EstaPorVencer(DateTime hoy) =>
        FechaVencimiento is { } vence && !EstaVencido(hoy) && hoy.Date >= vence.Date.AddDays(-DiasAvisoVencimiento);

    public string ClaveAvisoVencimiento(DateTime hoy) =>
        $"{(EstaVencido(hoy) ? "vencido" : "por-vencer")}:{Codigo}:{FechaVencimiento:yyyyMMdd}";

    public int? DiasParaVencer(DateTime hoy) => FechaVencimiento is { } vence ? (vence.Date - hoy.Date).Days : null;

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

    // POLIMORFISMO: redefine (override) Equals y GetHashCode de object y sobrecarga los operadores == y !=.
    // Dos productos son el mismo si tienen el mismo código.
    public override bool Equals(object? obj) => obj is Producto otro && otro.Codigo == Codigo;
    public override int GetHashCode() => Codigo.GetHashCode();
    public static bool operator ==(Producto? a, Producto? b) => a is null ? b is null : a.Equals(b);
    public static bool operator !=(Producto? a, Producto? b) => !(a == b);

    public bool TieneCodigoBarras(string? codigoBarras) =>
        CodigoBarras != null && string.Equals(CodigoBarras, codigoBarras?.Trim(), StringComparison.OrdinalIgnoreCase);

    internal void Modificar(DatosProducto datos)
    {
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

    internal void DevolverStock(decimal cantidad) => Cantidad += cantidad;

    internal void DarDeBaja() => Activo = false;

    internal string? UnificarCategoria()
    {
        var unificada = Categorias.Unificar(Categoria);
        if (unificada == Categoria) return null;
        var anterior = Categoria;
        Categoria = unificada;
        return anterior;
    }

    internal void AplicarPromocion(decimal porcentaje)
    {
        if (porcentaje is < 0 or >= 100)
            throw new ReglaNegocioException("El descuento tiene que ser un porcentaje de 0 a 99.");
        PorcentajePromocion = porcentaje;
    }

    public decimal PrecioAjustado(decimal porcentaje) => Calculo.Ajustar(PrecioFinal, porcentaje);

    public bool AdmiteAjuste(decimal porcentaje) => PrecioAjustado(porcentaje) > PrecioCosto;

    internal void AjustarPrecio(decimal porcentaje)
    {
        if (!AdmiteAjuste(porcentaje))
            throw new ReglaNegocioException($"Con ese ajuste, «{Descripcion}» quedaría a un precio menor o igual a su costo.");
        MargenGanancia = Calculo.MargenPara(PrecioCosto, PrecioAjustado(porcentaje));
    }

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
