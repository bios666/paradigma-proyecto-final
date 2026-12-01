using System.Text;

namespace StockVentas.Escritorio.Soporte;

/// <summary>
/// Guarda solo, sin preguntar, el único archivo credenciales.txt en el Escritorio del usuario.
/// Si ya existe, se reemplaza.
/// </summary>
public static class CredencialesEnEscritorio
{
    public static string Guardar(CredencialesGeneradas credenciales, DateTime fecha)
    {
        var carpeta = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        if (string.IsNullOrEmpty(carpeta) || !Directory.Exists(carpeta))
            carpeta = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        var ruta = Path.Combine(carpeta, ArchivoCredenciales.NombreArchivo);
        try
        {
            File.WriteAllText(ruta, ArchivoCredenciales.ConstruirTexto(credenciales, fecha), new UTF8Encoding(true));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new ReglaNegocioException(
                "No se pudo guardar credenciales.txt en el Escritorio. Anotá la contraseña y las contraseñas de respaldo que se muestran.");
        }
        return ruta;
    }
}
