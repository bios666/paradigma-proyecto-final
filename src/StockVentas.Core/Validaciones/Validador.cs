namespace StockVentas.Core.Validaciones;

/// <summary>Validaciones reutilizables. Todas lanzan <see cref="ReglaNegocioException"/>.</summary>
public static class Validador
{
    public static string TextoObligatorio(string? valor, string campo)
    {
        if (string.IsNullOrWhiteSpace(valor))
            throw new ReglaNegocioException($"{campo} es obligatorio.");
        return valor.Trim();
    }

    public static void MontoPositivo(decimal monto, string campo)
    {
        if (monto <= 0)
            throw new ReglaNegocioException($"{campo} debe ser mayor a 0.");
    }

    public static void MontoNoNegativo(decimal monto, string campo)
    {
        if (monto < 0)
            throw new ReglaNegocioException($"{campo} no puede ser negativo.");
    }

    public static void Dni(int dni)
    {
        if (dni < ReglasSistema.DniMinimo || dni > ReglasSistema.DniMaximo)
            throw new ReglaNegocioException("El DNI debe tener 7 u 8 números, sin puntos ni letras.");
    }

    public static void Contrasena(string? contrasena)
    {
        if (string.IsNullOrEmpty(contrasena) || contrasena.Length < ReglasSistema.LargoMinimoContrasena)
            throw new ReglaNegocioException(
                $"La contraseña debe tener al menos {ReglasSistema.LargoMinimoContrasena} caracteres.");
    }

    public static string MensajeStockInsuficiente(string descripcion, decimal disponibles, UnidadMedida unidad = UnidadMedida.Unidad)
    {
        if (disponibles <= 0) return $"No hay stock de «{descripcion}».";
        var quedan = unidad == UnidadMedida.Kg
            ? $"Quedan {Formato.Stock(disponibles, unidad)} ({Formato.Numero(disponibles * 1000m)} gr)"
            : disponibles == 1 ? "Queda 1 unidad" : $"Quedan {Formato.Stock(disponibles, unidad)}";
        return $"No hay suficiente stock de «{descripcion}». {quedan}.";
    }
}
