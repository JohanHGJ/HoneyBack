namespace HoneyBack.Models;

public class EmpresaGasto
{
    public Guid GastoId { get; set; }

    public int UsuarioId { get; set; }

    public DateOnly Fecha { get; set; }

    public string Proveedor { get; set; } = null!;

    public string Concepto { get; set; } = null!;

    public decimal Monto { get; set; }

    public string Categoria { get; set; } = null!;

    public Guid? CuentaId { get; set; }

    public DateTime FechaCreacion { get; set; }

    public virtual Usuario Usuario { get; set; } = null!;

    public virtual EmpresaCuenta? Cuenta { get; set; }
}
