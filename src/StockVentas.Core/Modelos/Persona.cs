namespace StockVentas.Core.Modelos;

/// <summary>
/// CLASE ABSTRACTA (Paradigma OO): reúne lo que tienen en común Cliente, Empleado y Administrador
/// para definirlo una sola vez. No se crean objetos «Persona» sueltos, solo de sus subclases.
///
/// ENCAPSULAMIENTO: los atributos se pueden leer desde afuera, pero solo la propia clase los cambia
/// (setter privado). Hacer «persona.Dni = 5» desde otra clase no compila.
/// </summary>
public abstract class Persona : IBuscable, IMostrable
{
    // ---- Estado (atributos) ----
    [JsonInclude] public string Nombre { get; private set; } = string.Empty;
    [JsonInclude] public string Apellido { get; private set; } = string.Empty;
    [JsonInclude] public int Dni { get; private set; }

    /// <summary>Lo usa el lector de archivos JSON para reconstruir el objeto.</summary>
    protected Persona() { }

    /// <summary>Constructor: un objeto Persona nunca nace con datos inválidos.</summary>
    protected Persona(string nombre, string apellido, int dni)
    {
        Validador.Dni(dni);
        CambiarNombre(nombre, apellido);
        Dni = dni;
    }

    /// <summary>
    /// Para un usuario del sistema que no es una persona registrada (el administrador):
    /// solo tiene un nombre para mostrar y no tiene DNI (queda en 0).
    /// </summary>
    protected Persona(string nombreParaMostrar)
    {
        Nombre = nombreParaMostrar;
    }

    // ---- Comportamiento (métodos) ----

    public string NombreCompleto => $"{Nombre} {Apellido}".Trim();

    /// <summary>POLIMORFISMO: cada subclase responde este mensaje a su manera.</summary>
    public abstract string Rol { get; }

    /// <summary>POLIMORFISMO: Empleado, Administrador y Cliente muestran su información a su manera.</summary>
    public virtual string MostrarInfo() => $"{Rol}: {NombreCompleto} (DNI {Dni})";

    /// <summary>Busca por DNI o por parte del nombre (sin acentos ni mayúsculas).</summary>
    public bool Coincide(string texto) =>
        Dni.ToString().Contains(texto.Trim()) ||
        Cadenas.Normalizar(NombreCompleto).Contains(Cadenas.Normalizar(texto));

    // ---- IDENTIDAD: dos objetos Persona son «la misma persona» si tienen el mismo DNI ----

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
