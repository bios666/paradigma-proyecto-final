using System.Text;

namespace StockVentas.Core.Utilidades;

/// <summary>Arma el texto del archivo .txt con las credenciales del administrador. La pantalla decide dónde se guarda.</summary>
public static class ArchivoCredenciales
{
    public const string NombreArchivo = "credenciales.txt";

    public static string ConstruirTexto(CredencialesGeneradas credenciales, DateTime fecha)
    {
        var sb = new StringBuilder();
        sb.AppendLine("SISTEMA DE GESTIÓN DE STOCK Y VENTAS");
        sb.AppendLine("CREDENCIALES DEL ADMINISTRADOR - CONFIDENCIAL");
        sb.AppendLine($"Generado el {Formato.Fecha(fecha)}");
        sb.AppendLine();
        sb.AppendLine("Contraseñas de respaldo (se pueden usar todas las veces que haga falta si olvidás la contraseña):");
        for (var i = 0; i < credenciales.CodigosRespaldo.Count; i++)
            sb.AppendLine($"  {i + 1,2}. {credenciales.CodigosRespaldo[i]}");
        sb.AppendLine();
        sb.AppendLine("Si cambiás la contraseña o generás contraseñas nuevas, las de este archivo dejaran de funcionar.");
        return sb.ToString();
    }
}
