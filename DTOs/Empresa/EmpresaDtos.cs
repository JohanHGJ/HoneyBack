using System.ComponentModel.DataAnnotations;

namespace HoneyBack.DTOs.Empresa
{
    public static class EmpresaValores
    {
        public const string MontoMinimo = "0.01";
        public const string MontoMaximo = "9999999999999.99";
        public const string SaldoMinimo = "-9999999999999.99";

        public const string TiposCuenta = "^(corriente|ahorro|efectivo|otro)$";
        public const string EstadosIngreso = "^(cobrado|pendiente|cancelado)$";
        public const string EstadosFactura = "^(pendiente|pagada|vencida)$";
        public const string CategoriasGasto =
            "^(Personal|Nómina|Proveedor|Renta|Marketing|Tecnología|Transporte|Servicios|Impuestos|Otro)$";
    }

    public class EmpresaCuentaDto
    {
        public Guid Id { get; set; }
        public string Nombre { get; set; } = "";
        public string Banco { get; set; } = "";
        public decimal Saldo { get; set; }
        public string Tipo { get; set; } = "";
        public DateTime CreatedAt { get; set; }
    }

    public class EmpresaCuentaGuardarDto
    {
        /// <summary>Identificador generado por el cliente al crear; se ignora al actualizar.</summary>
        public Guid? Id { get; set; }

        [Required(ErrorMessage = "El nombre de la cuenta es obligatorio")]
        [StringLength(100, ErrorMessage = "El nombre no puede exceder 100 caracteres")]
        public string Nombre { get; set; } = "";

        [StringLength(100, ErrorMessage = "El banco no puede exceder 100 caracteres")]
        public string? Banco { get; set; }

        [Range(typeof(decimal), EmpresaValores.SaldoMinimo, EmpresaValores.MontoMaximo, ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true, ErrorMessage = "El saldo está fuera del rango permitido")]
        public decimal Saldo { get; set; }

        [Required]
        [RegularExpression(EmpresaValores.TiposCuenta, ErrorMessage = "Tipo de cuenta no válido")]
        public string Tipo { get; set; } = "";
    }

    public class EmpresaIngresoDto
    {
        public Guid Id { get; set; }
        public DateOnly Fecha { get; set; }
        public string Cliente { get; set; } = "";
        public string Concepto { get; set; } = "";
        public decimal Monto { get; set; }
        public string Estado { get; set; } = "";
        public Guid? CuentaId { get; set; }
    }

    public class EmpresaIngresoGuardarDto
    {
        /// <summary>Identificador generado por el cliente al crear; se ignora al actualizar.</summary>
        public Guid? Id { get; set; }

        [Required(ErrorMessage = "La fecha es obligatoria")]
        public DateOnly? Fecha { get; set; }

        [StringLength(150, ErrorMessage = "El cliente no puede exceder 150 caracteres")]
        public string? Cliente { get; set; }

        [StringLength(300, ErrorMessage = "El concepto no puede exceder 300 caracteres")]
        public string? Concepto { get; set; }

        [Range(typeof(decimal), EmpresaValores.MontoMinimo, EmpresaValores.MontoMaximo, ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true, ErrorMessage = "El monto debe ser mayor que cero")]
        public decimal Monto { get; set; }

        [Required]
        [RegularExpression(EmpresaValores.EstadosIngreso, ErrorMessage = "Estado de ingreso no válido")]
        public string Estado { get; set; } = "";

        public Guid? CuentaId { get; set; }
    }

    public class EmpresaGastoDto
    {
        public Guid Id { get; set; }
        public DateOnly Fecha { get; set; }
        public string Proveedor { get; set; } = "";
        public string Concepto { get; set; } = "";
        public decimal Monto { get; set; }
        public string Categoria { get; set; } = "";
        public Guid? CuentaId { get; set; }
    }

    public class EmpresaGastoGuardarDto
    {
        /// <summary>Identificador generado por el cliente al crear; se ignora al actualizar.</summary>
        public Guid? Id { get; set; }

        [Required(ErrorMessage = "La fecha es obligatoria")]
        public DateOnly? Fecha { get; set; }

        [StringLength(150, ErrorMessage = "El proveedor no puede exceder 150 caracteres")]
        public string? Proveedor { get; set; }

        [StringLength(300, ErrorMessage = "El concepto no puede exceder 300 caracteres")]
        public string? Concepto { get; set; }

        [Range(typeof(decimal), EmpresaValores.MontoMinimo, EmpresaValores.MontoMaximo, ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true, ErrorMessage = "El monto debe ser mayor que cero")]
        public decimal Monto { get; set; }

        [Required]
        [RegularExpression(EmpresaValores.CategoriasGasto, ErrorMessage = "Categoría de gasto no válida")]
        public string Categoria { get; set; } = "";

        public Guid? CuentaId { get; set; }
    }

    public class EmpresaFacturaDto
    {
        public Guid Id { get; set; }
        public string Numero { get; set; } = "";
        public string Cliente { get; set; } = "";
        public string Concepto { get; set; } = "";
        public decimal Monto { get; set; }
        public DateOnly Fecha { get; set; }
        public DateOnly Vencimiento { get; set; }
        public string Estado { get; set; } = "";
        public Guid? IngresoId { get; set; }
    }

    public class EmpresaFacturaGuardarDto
    {
        /// <summary>Identificador generado por el cliente al crear; se ignora al actualizar.</summary>
        public Guid? Id { get; set; }

        [StringLength(150, ErrorMessage = "El cliente no puede exceder 150 caracteres")]
        public string? Cliente { get; set; }

        [StringLength(300, ErrorMessage = "El concepto no puede exceder 300 caracteres")]
        public string? Concepto { get; set; }

        [Range(typeof(decimal), EmpresaValores.MontoMinimo, EmpresaValores.MontoMaximo, ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true, ErrorMessage = "El monto debe ser mayor que cero")]
        public decimal Monto { get; set; }

        [Required(ErrorMessage = "La fecha es obligatoria")]
        public DateOnly? Fecha { get; set; }

        [Required(ErrorMessage = "La fecha de vencimiento es obligatoria")]
        public DateOnly? Vencimiento { get; set; }

        [Required]
        [RegularExpression(EmpresaValores.EstadosFactura, ErrorMessage = "Estado de factura no válido")]
        public string Estado { get; set; } = "";
    }

    public class EmpresaPagarFacturaDto
    {
        public Guid? CuentaId { get; set; }

        /// <summary>Identificador que tendrá el ingreso generado.</summary>
        public Guid? IngresoId { get; set; }
    }

    public class EmpresaNegocioDto
    {
        [StringLength(150)] public string? Nombre { get; set; }
        [StringLength(50)] public string? Tipo { get; set; }
        [StringLength(30)] public string? Rfc { get; set; }
        [StringLength(60)] public string? Pais { get; set; }
        [StringLength(80)] public string? Ciudad { get; set; }
        [StringLength(30)] public string? Tel { get; set; }
        [StringLength(200)] public string? Web { get; set; }
        [StringLength(150)] public string? Correo { get; set; }
        [StringLength(500)] public string? Desc { get; set; }
    }

    public class EmpresaMonedaDto
    {
        [Required]
        [RegularExpression("^[A-Z]{3}$", ErrorMessage = "Código de moneda no válido")]
        public string MonedaSel { get; set; } = "COP";

        [Required]
        [RegularExpression("^[a-z]{2,3}(-[A-Za-z0-9]{2,8})?$", ErrorMessage = "Formato regional no válido")]
        public string LocaleSel { get; set; } = "es-CO";

        public bool ShowCents { get; set; }
        public bool ShowSymbol { get; set; } = true;
    }

    public class EmpresaConfiguracionDto
    {
        [Required] public EmpresaNegocioDto Negocio { get; set; } = new();
        [Required] public EmpresaMonedaDto Moneda { get; set; } = new();
    }

    public class EmpresaDatosDto
    {
        /// <summary>Ausente cuando el usuario todavía no ha guardado la configuración.</summary>
        public EmpresaConfiguracionDto? Configuracion { get; set; }
        public List<EmpresaCuentaDto> Cuentas { get; set; } = new();
        public List<EmpresaIngresoDto> Ingresos { get; set; } = new();
        public List<EmpresaGastoDto> Gastos { get; set; } = new();
        public List<EmpresaFacturaDto> Facturas { get; set; } = new();
    }

    /// <summary>Respuesta de las operaciones que pueden mover el saldo de una cuenta.</summary>
    public class EmpresaResultadoDto
    {
        public EmpresaIngresoDto? Ingreso { get; set; }
        public EmpresaGastoDto? Gasto { get; set; }
        public EmpresaFacturaDto? Factura { get; set; }
        public List<EmpresaCuentaDto> Cuentas { get; set; } = new();
    }

    public class EmpresaImportarCuentaDto : EmpresaCuentaGuardarDto
    {
        public DateTime? CreatedAt { get; set; }
    }

    public class EmpresaImportarFacturaDto : EmpresaFacturaGuardarDto
    {
        [StringLength(12)] public string? Numero { get; set; }
        public Guid? IngresoId { get; set; }
    }

    /// <summary>Datos que el navegador guardaba en localStorage antes de que el módulo tuviera API.</summary>
    public class EmpresaImportarDto
    {
        public EmpresaConfiguracionDto? Configuracion { get; set; }
        [MaxLength(50)] public List<EmpresaImportarCuentaDto> Cuentas { get; set; } = new();
        [MaxLength(5000)] public List<EmpresaIngresoGuardarDto> Ingresos { get; set; } = new();
        [MaxLength(5000)] public List<EmpresaGastoGuardarDto> Gastos { get; set; } = new();
        [MaxLength(5000)] public List<EmpresaImportarFacturaDto> Facturas { get; set; } = new();
    }
}
