namespace HoneyBack.Models;

public class EmpresaFactura
{
    public Guid FacturaId { get; set; }

    public int UsuarioId { get; set; }

    /// <summary>Número consecutivo por usuario; se muestra como "#0001".</summary>
    public int Consecutivo { get; set; }

    public string Cliente { get; set; } = null!;

    public string Concepto { get; set; } = null!;

    public decimal Monto { get; set; }

    public DateOnly Fecha { get; set; }

    public DateOnly Vencimiento { get; set; }

    public string Estado { get; set; } = null!;

    /// <summary>Ingreso que se registró al marcar la factura como pagada.</summary>
    public Guid? IngresoId { get; set; }

    public DateTime FechaCreacion { get; set; }

    public virtual Usuario Usuario { get; set; } = null!;

    public virtual EmpresaIngreso? Ingreso { get; set; }
}
