namespace HoneyBack.Models;

public class EmpresaCuenta
{
    public Guid CuentaId { get; set; }

    public int UsuarioId { get; set; }

    public string Nombre { get; set; } = null!;

    public string? Banco { get; set; }

    public decimal Saldo { get; set; }

    public string Tipo { get; set; } = null!;

    public DateTime FechaCreacion { get; set; }

    public virtual Usuario Usuario { get; set; } = null!;
}
