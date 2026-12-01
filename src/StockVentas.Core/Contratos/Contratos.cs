namespace StockVentas.Core.Contratos;

/// <summary>Da la fecha y hora actual. En las pruebas se reemplaza por un reloj que se puede adelantar.</summary>
public interface IReloj
{
    DateTime Ahora { get; }
}

/// <summary>Convierte una contraseña en un hash y la verifica. La contraseña nunca se guarda como texto.</summary>
public interface IHasherContrasenas
{
    string Hashear(string contrasena);
    bool Verificar(string contrasena, string hashGuardado);
}

public sealed record InfoRespaldo(string Nombre, DateTime Fecha, long TamanoBytes);

/// <summary>Copias de seguridad de los datos (la implementación con archivos .zip está en Infrastructure).</summary>
public interface IServicioRespaldo
{
    /// <summary>Crea una copia comprimida de los datos y devuelve su nombre.</summary>
    string CrearRespaldo(string motivo);
    IReadOnlyList<InfoRespaldo> Listar();
    void Restaurar(string nombre);
}

/// <summary>
/// INTERFAZ (como IBuscable del TP): un contrato que cumplen clases sin relación de herencia
/// (Producto, Cliente, Empleado). Así el Comercio puede buscar en cualquiera de ellas de la misma forma.
/// </summary>
public interface IBuscable
{
    bool Coincide(string texto);
}

/// <summary>INTERFAZ: todo objeto que sabe describirse a sí mismo en un texto (MostrarInfo del TP).</summary>
public interface IMostrable
{
    string MostrarInfo();
}
