using HoneyBack.DTOs.Empresa;

namespace HoneyBack.Servicios
{
    /// <summary>
    /// Módulo Empresa. Todas las operaciones se limitan a los datos del usuario indicado;
    /// un identificador de otro usuario se trata como inexistente (devuelve null o false).
    /// </summary>
    public interface IEmpresaService
    {
        Task<EmpresaDatosDto> ObtenerDatosAsync(int usuarioId);
        Task<EmpresaConfiguracionDto> GuardarConfiguracionAsync(int usuarioId, EmpresaConfiguracionDto dto);

        /// <summary>Carga los datos que el navegador tenía en localStorage. Devuelve false si el usuario ya tiene datos.</summary>
        Task<bool> ImportarAsync(int usuarioId, EmpresaImportarDto dto);

        Task<EmpresaCuentaDto> CrearCuentaAsync(int usuarioId, EmpresaCuentaGuardarDto dto);
        Task<EmpresaCuentaDto?> ActualizarCuentaAsync(int usuarioId, Guid id, EmpresaCuentaGuardarDto dto);
        Task<bool> EliminarCuentaAsync(int usuarioId, Guid id);

        Task<EmpresaResultadoDto> CrearIngresoAsync(int usuarioId, EmpresaIngresoGuardarDto dto);
        Task<EmpresaResultadoDto?> ActualizarIngresoAsync(int usuarioId, Guid id, EmpresaIngresoGuardarDto dto);
        Task<EmpresaResultadoDto?> EliminarIngresoAsync(int usuarioId, Guid id);

        Task<EmpresaResultadoDto> CrearGastoAsync(int usuarioId, EmpresaGastoGuardarDto dto);
        Task<EmpresaResultadoDto?> ActualizarGastoAsync(int usuarioId, Guid id, EmpresaGastoGuardarDto dto);
        Task<EmpresaResultadoDto?> EliminarGastoAsync(int usuarioId, Guid id);

        Task<EmpresaFacturaDto> CrearFacturaAsync(int usuarioId, EmpresaFacturaGuardarDto dto);
        Task<EmpresaFacturaDto?> ActualizarFacturaAsync(int usuarioId, Guid id, EmpresaFacturaGuardarDto dto);
        Task<bool> EliminarFacturaAsync(int usuarioId, Guid id);

        /// <summary>Marca la factura como pagada, registra el ingreso cobrado y suma el monto a la cuenta.</summary>
        Task<EmpresaResultadoDto?> PagarFacturaAsync(int usuarioId, Guid id, Guid? cuentaId, Guid? ingresoId);
    }
}
