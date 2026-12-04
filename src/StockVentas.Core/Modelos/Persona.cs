namespace StockVentas.Core.Modelos;

/// <summary>
/// HERENCIA: es la superclase de Cliente y de Empleado (y, a través de Empleado, de Administrador).
/// Nombre, apellido y DNI se definen una sola vez acá y las subclases los heredan.
/// POLIMORFISMO: implementa IBuscable e IMostrable, así el Comercio le envía Coincide() y MostrarInfo()
/// igual que a un Producto, aunque no tengan relación de herencia.
/// </summary>
public abstract class Persona : IBuscable, IMostrable
{
    [JsonInclude] public string Nombre { get; private set; } = string.Empty;
    [JsonInclude] public string Apellido { get; private set; } = string.Empty;
    [JsonInclude] public int Dni { get; private set; }

    // HERENCIA: los constructores son protegidos; los usan las subclases con base(...).
    protected Persona() { }

    protected Persona(string nombre, string apellido, int dni)
    {
        Validador.Dni(dni);
        CambiarNombre(nombre, apellido);
        Dni = dni;
    }

    protected Persona(string nombreParaMostrar)
    {
        Nombre = nombreParaMostrar;
    }

    public string NombreCompleto => $"{Nombre} {Apellido}".Trim();

    // POLIMORFISMO: Rol es abstracto; cada subclase responde este mensaje a su manera.
    public abstract string Rol { get; }

    // POLIMORFISMO: MostrarInfo es virtual; Empleado, Administrador y Cliente la redefinen (override).
    public virtual string MostrarInfo() => $"{Rol}: {NombreCompleto} (DNI {Dni})";

    public bool Coincide(string texto) =>
        Dni.ToString().Contains(texto.Trim()) ||
        Cadenas.Normalizar(NombreCompleto).Contains(Cadenas.Normalizar(texto));

    // POLIMORFISMO: redefine (override) Equals y GetHashCode de object y sobrecarga los operadores == y !=.
    // Dos personas son la misma si tienen el mismo DNI.
    public override bool Equals(object? obj) => obj is Persona otra && otra.Dni == Dni;
    public override int GetHashCode() => Dni.GetHashCode();
    public static bool operator ==(Persona? a, Persona? b) => a is null ? b is null : a.Equals(b);
    public static bool operator !=(Persona? a, Persona? b) => !(a == b);

    protected void CambiarNombre(string nombre, string apellido)
    {
        var nombreLimpio = Validador.TextoObligatorio(nombre, "El nombre");
        var apellidoLimpio = Validador.TextoObligatorio(apellido, "El apellido");
        Nombre = nombreLimpio;
        Apellido = apellidoLimpio;
    }
}
