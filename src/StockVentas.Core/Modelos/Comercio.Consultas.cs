namespace StockVentas.Core.Modelos;

public partial class Comercio
{
    public ResultadoHistorial BuscarVentas(Empleado? usuario, FiltroVentas filtro)
    {
        ExigirSesion(usuario);

        var consulta = Ventas;
        if (filtro.Desde is { } desde) consulta = consulta.Where(v => v.FechaVenta >= desde);
        if (filtro.Hasta is { } hasta) consulta = consulta.Where(v => v.FechaVenta <= hasta);
        if (filtro.DniEmpleado is { } dniEmpleado) consulta = consulta.Where(v => v.DniEmpleado == dniEmpleado);
        if (filtro.DniCliente is { } dniCliente) consulta = consulta.Where(v => v.DniCliente == dniCliente);
        if (filtro.Canceladas is { } canceladas) consulta = consulta.Where(v => v.EstaCancelada == canceladas);
        if (filtro.Motivo is { } motivo) consulta = consulta.Where(v => v.Cancelacion?.Motivo == motivo);

        var ventas = consulta.OrderByDescending(v => v.NumeroVenta).ToList();
        return new ResultadoHistorial(ventas, ventas.Where(v => !v.EstaCancelada).Sum(v => v.Total));
    }

    public IReadOnlyList<EntradaBitacora> ConsultarBitacora(Empleado? usuario, DateTime? desde = null, DateTime? hasta = null)
    {
        ExigirAdministrador(usuario);
        return _bitacora
            .Where(e => (desde == null || e.Fecha >= desde) && (hasta == null || e.Fecha <= hasta))
            .OrderByDescending(e => e.Fecha)
            .ToList();
    }

    public IReadOnlyList<ProductoFallido> ListarFallidos(Empleado? usuario, DateTime? desde = null, DateTime? hasta = null)
    {
        ExigirAdministrador(usuario);
        return Ventas
            .Where(v => v.Cancelacion is { Motivo: MotivoCancelacion.Fallido } c &&
                        (desde == null || c.Fecha >= desde) && (hasta == null || c.Fecha <= hasta))
            .SelectMany(v => v.Productos.Select(l => new ProductoFallido(
                v.Cancelacion!.Fecha, l.CodigoProducto, l.Descripcion, l.Cantidad, l.CostoUnitario, v.NumeroVenta, l.UnidadMedida)))
            .OrderByDescending(f => f.Fecha)
            .ToList();
    }

    public IReadOnlyList<ProductoVendido> VentasPorProducto(Empleado? usuario, DateTime desde, DateTime hasta)
    {
        ExigirAdministrador(usuario);
        var vendidos = Ventas
            .Where(v => !v.EstaCancelada && v.FechaVenta >= desde && v.FechaVenta <= hasta)
            .SelectMany(v => v.Productos)
            .GroupBy(l => l.CodigoProducto)
            .ToDictionary(g => g.Key, g => (Descripcion: g.Last().Descripcion, Unidades: g.Sum(l => l.Cantidad),
                                            Importe: g.Sum(l => l.Subtotal), Unidad: g.Last().UnidadMedida));

        var resultado = vendidos.Select(x => new ProductoVendido(x.Key,
            BuscarProducto(x.Key)?.Descripcion ?? x.Value.Descripcion, x.Value.Unidades, x.Value.Importe, x.Value.Unidad)).ToList();
        resultado.AddRange(_productos.Where(p => p.Activo && !vendidos.ContainsKey(p.Codigo))
                                     .Select(p => new ProductoVendido(p.Codigo, p.Descripcion, 0, 0m, p.UnidadMedida)));
        return resultado;
    }

    public IReadOnlyList<Venta> VentasCanceladas(Empleado? usuario, DateTime desde, DateTime hasta)
    {
        ExigirAdministrador(usuario);
        return Ventas.Where(v => v.Cancelacion is { } c && c.Fecha >= desde && c.Fecha <= hasta)
                     .OrderByDescending(v => v.Cancelacion!.Fecha)
                     .ToList();
    }

    public IReadOnlyList<Producto> ProductosVencidosSinVender(Empleado? usuario)
    {
        ExigirAdministrador(usuario);
        return _productos.Where(p => p.Activo && p.Cantidad > 0 && p.EstaVencido(_reloj.Ahora))
                         .OrderBy(p => p.FechaVencimiento)
                         .ToList();
    }

    public ReporteGanancias CalcularGanancias(Empleado? usuario, DateTime desde, DateTime hasta)
    {
        ExigirAdministrador(usuario);

        var vigentes = Ventas.Where(v => !v.EstaCancelada && v.FechaVenta >= desde && v.FechaVenta <= hasta).ToList();
        var ventas = vigentes.Sum(v => v.Subtotal);
        var costo = vigentes.Sum(v => v.CostoTotal);
        var costoVencidos = Ventas
            .Where(v => v.Cancelacion is { Motivo: MotivoCancelacion.Vencido } c && c.Fecha >= desde && c.Fecha <= hasta)
            .Sum(v => v.CostoTotal);

        return new ReporteGanancias(ventas, costo, costoVencidos, ventas - costo - costoVencidos);
    }

    public void CambiarRecargo(Empleado? usuario, MedioPago medio, decimal porcentaje)
    {
        var admin = ExigirAdministrador(usuario);
        if (!TieneRecargo(medio))
            throw new ReglaNegocioException($"{Formato.Nombre(medio)} no tiene recargo.");
        Validador.MontoNoNegativo(porcentaje, "El recargo");

        var anterior = PorcentajeRecargo(medio);
        if (anterior == porcentaje) return;
        if (medio == MedioPago.Tarjeta) PorcentajeRecargoTarjeta = porcentaje;
        else PorcentajeRecargoQR = porcentaje;
        Registrar(admin, $"Recargo de {Formato.Nombre(medio).ToLowerInvariant()} modificado",
            $"De {anterior:0.##}% a {porcentaje:0.##}%.");
    }

    public void CambiarRecargoTarjeta(Empleado? usuario, decimal porcentaje) =>
        CambiarRecargo(usuario, MedioPago.Tarjeta, porcentaje);

    public string CrearCopiaDeTurno(Empleado? usuario)
    {
        var quien = ExigirSesion(usuario);
        if (_respaldo == null) throw new ReglaNegocioException("Las copias de seguridad no están disponibles.");
        var usuarioSeguro = new string(quien.Usuario.Where(char.IsLetterOrDigit).ToArray());
        return _respaldo.CrearRespaldo($"turno-{usuarioSeguro}");
    }

    public IReadOnlyList<InfoRespaldo> ListarCopias(Empleado? usuario)
    {
        ExigirAdministrador(usuario);
        return _respaldo?.Listar() ?? Array.Empty<InfoRespaldo>();
    }

    public void AutorizarRestauracion(Empleado? usuario) => ExigirAdministrador(usuario);

    public void RegistrarRestauracion(Empleado? usuario, string nombreCopia)
    {
        var admin = ExigirAdministrador(usuario);
        Registrar(admin, "Copia de seguridad restaurada", $"Se restauró «{nombreCopia}».");
    }
}
