namespace StockVentas.Core.Validaciones;

/// <summary>
/// Error de regla de negocio. El mensaje está escrito en lenguaje común
/// y se puede mostrar tal cual al usuario.
/// </summary>
public class ReglaNegocioException : Exception
{
    public ReglaNegocioException(string mensaje) : base(mensaje) { }
}

/// <summary>
/// Problema al leer o escribir los archivos de datos. El mensaje se puede mostrar al usuario.
/// </summary>
public class AlmacenamientoException : Exception
{
    public IReadOnlyList<string> Problemas { get; }

    public AlmacenamientoException(string mensaje, Exception? causa = null, IReadOnlyList<string>? problemas = null)
        : base(mensaje, causa)
    {
        Problemas = problemas ?? Array.Empty<string>();
    }
}
