namespace HoneyBack.Models;

/// <summary>Datos del negocio y formato de moneda. Una fila por usuario.</summary>
public class EmpresaConfiguracion
{
    public int UsuarioId { get; set; }

    public string Nombre { get; set; } = "";

    public string Tipo { get; set; } = "SAS";

    public string IdentificacionFiscal { get; set; } = "";

    public string Pais { get; set; } = "Colombia";

    public string Ciudad { get; set; } = "";

    public string Telefono { get; set; } = "";

    public string SitioWeb { get; set; } = "";

    public string Correo { get; set; } = "";

    public string Descripcion { get; set; } = "";

    public string Moneda { get; set; } = "COP";

    public string Locale { get; set; } = "es-CO";

    public bool MostrarCentavos { get; set; }

    public bool MostrarSimbolo { get; set; } = true;

    public DateTime FechaActualizacion { get; set; }

    public virtual Usuario Usuario { get; set; } = null!;
}
