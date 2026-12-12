using System.Text.RegularExpressions;
using HoneyBack.DTOs.Empresa;
using HoneyBack.Models;
using Microsoft.EntityFrameworkCore;

namespace HoneyBack.Servicios
{
    public class EmpresaService : IEmpresaService
    {
        private const int MaxCuentas = 50;
        private const int MaxRegistrosPorTipo = 10_000;
        private const string Cobrado = "cobrado";
        private const string Pagada = "pagada";

        private readonly HoneyBalanceDbContext _context;

        public EmpresaService(HoneyBalanceDbContext context)
        {
            _context = context;
        }

        public async Task<EmpresaDatosDto> ObtenerDatosAsync(int usuarioId)
        {
            var configuracion = await _context.EmpresaConfiguraciones.AsNoTracking()
                .FirstOrDefaultAsync(c => c.UsuarioId == usuarioId);

            return new EmpresaDatosDto
            {
                Configuracion = configuracion is null ? null : Mapear(configuracion),
                Cuentas = await CuentasAsync(usuarioId),
                Ingresos = (await _context.EmpresaIngresos.AsNoTracking()
                    .Where(i => i.UsuarioId == usuarioId)
                    .OrderByDescending(i => i.FechaCreacion)
                    .ToListAsync()).Select(Mapear).ToList(),
                Gastos = (await _context.EmpresaGastos.AsNoTracking()
                    .Where(g => g.UsuarioId == usuarioId)
                    .OrderByDescending(g => g.FechaCreacion)
                    .ToListAsync()).Select(Mapear).ToList(),
                Facturas = (await _context.EmpresaFacturas.AsNoTracking()
                    .Where(f => f.UsuarioId == usuarioId)
                    .OrderByDescending(f => f.Consecutivo)
                    .ToListAsync()).Select(Mapear).ToList(),
            };
        }

        public async Task<EmpresaConfiguracionDto> GuardarConfiguracionAsync(int usuarioId, EmpresaConfiguracionDto dto)
        {
            var configuracion = await _context.EmpresaConfiguraciones.FirstOrDefaultAsync(c => c.UsuarioId == usuarioId);
            if (configuracion is null)
            {
                configuracion = new EmpresaConfiguracion { UsuarioId = usuarioId };
                _context.EmpresaConfiguraciones.Add(configuracion);
            }

            Aplicar(configuracion, dto);
            await _context.SaveChangesAsync();
            return Mapear(configuracion);
        }

        public Task<bool> ImportarAsync(int usuarioId, EmpresaImportarDto dto) => EnTransaccionAsync(async () =>
        {
            var tieneDatos =
                await _context.EmpresaCuentas.AnyAsync(c => c.UsuarioId == usuarioId) ||
                await _context.EmpresaIngresos.AnyAsync(i => i.UsuarioId == usuarioId) ||
                await _context.EmpresaGastos.AnyAsync(g => g.UsuarioId == usuarioId) ||
                await _context.EmpresaFacturas.AnyAsync(f => f.UsuarioId == usuarioId);
            if (tieneDatos)
                return false;

            if (dto.Configuracion is not null &&
                !await _context.EmpresaConfiguraciones.AnyAsync(c => c.UsuarioId == usuarioId))
            {
                var configuracion = new EmpresaConfiguracion { UsuarioId = usuarioId };
                Aplicar(configuracion, dto.Configuracion);
                _context.EmpresaConfiguraciones.Add(configuracion);
            }

            // Los identificadores del navegador se reemplazan por nuevos: la clave primaria es
            // global y un id repetido de otro usuario haría fallar la importación.
            var ahora = Ahora();
            var cuentas = new Dictionary<Guid, Guid>();
            foreach (var origen in dto.Cuentas)
            {
                var origenId = origen.Id ?? Guid.NewGuid();
                if (!cuentas.TryAdd(origenId, Guid.NewGuid()))
                    continue;
                var cuenta = new EmpresaCuenta
                {
                    CuentaId = cuentas[origenId],
                    UsuarioId = usuarioId,
                    FechaCreacion = origen.CreatedAt is { } creada
                        ? DateTime.SpecifyKind(creada.ToUniversalTime(), DateTimeKind.Unspecified)
                        : ahora,
                };
                Aplicar(cuenta, origen);
                _context.EmpresaCuentas.Add(cuenta);
            }

            Guid? CuentaImportada(Guid? id) => id is not null && cuentas.TryGetValue(id.Value, out var nuevo) ? nuevo : null;

            var ingresos = new Dictionary<Guid, Guid>();
            foreach (var origen in dto.Ingresos)
            {
                var origenId = origen.Id ?? Guid.NewGuid();
                if (!ingresos.TryAdd(origenId, Guid.NewGuid()))
                    continue;
                var ingreso = new EmpresaIngreso { IngresoId = ingresos[origenId], UsuarioId = usuarioId, FechaCreacion = ahora };
                Aplicar(ingreso, origen);
                ingreso.CuentaId = CuentaImportada(origen.CuentaId);
                _context.EmpresaIngresos.Add(ingreso);
            }

            var gastosVistos = new HashSet<Guid>();
            foreach (var origen in dto.Gastos)
            {
                if (origen.Id is not null && !gastosVistos.Add(origen.Id.Value))
                    continue;
                var gasto = new EmpresaGasto { GastoId = Guid.NewGuid(), UsuarioId = usuarioId, FechaCreacion = ahora };
                Aplicar(gasto, origen);
                gasto.CuentaId = CuentaImportada(origen.CuentaId);
                _context.EmpresaGastos.Add(gasto);
            }

            var facturasVistas = new HashSet<Guid>();
            var consecutivos = new HashSet<int>();
            var siguiente = dto.Facturas.Select(f => ConsecutivoDe(f.Numero)).DefaultIfEmpty(0).Max() + 1;
            foreach (var origen in dto.Facturas)
            {
                if (origen.Id is not null && !facturasVistas.Add(origen.Id.Value))
                    continue;
                var consecutivo = ConsecutivoDe(origen.Numero);
                if (consecutivo <= 0 || !consecutivos.Add(consecutivo))
                {
                    consecutivo = siguiente++;
                    consecutivos.Add(consecutivo);
                }
                var factura = new EmpresaFactura
                {
                    FacturaId = Guid.NewGuid(),
                    UsuarioId = usuarioId,
                    Consecutivo = consecutivo,
                    FechaCreacion = ahora,
                    IngresoId = origen.IngresoId is not null && ingresos.TryGetValue(origen.IngresoId.Value, out var ingresoId) ? ingresoId : null,
                };
                Aplicar(factura, origen);
                _context.EmpresaFacturas.Add(factura);
            }

            await _context.SaveChangesAsync();
            return true;
        });

        public async Task<EmpresaCuentaDto> CrearCuentaAsync(int usuarioId, EmpresaCuentaGuardarDto dto)
        {
            if (await _context.EmpresaCuentas.CountAsync(c => c.UsuarioId == usuarioId) >= MaxCuentas)
                throw new ReglaNegocioException($"Límite de {MaxCuentas} cuentas alcanzado");

            var cuenta = new EmpresaCuenta { CuentaId = await IdNuevoAsync(_context.EmpresaCuentas, dto.Id), UsuarioId = usuarioId, FechaCreacion = Ahora() };
            Aplicar(cuenta, dto);
            _context.EmpresaCuentas.Add(cuenta);
            await _context.SaveChangesAsync();
            return Mapear(cuenta);
        }

        public async Task<EmpresaCuentaDto?> ActualizarCuentaAsync(int usuarioId, Guid id, EmpresaCuentaGuardarDto dto)
        {
            var cuenta = await _context.EmpresaCuentas.FirstOrDefaultAsync(c => c.CuentaId == id && c.UsuarioId == usuarioId);
            if (cuenta is null)
                return null;

            Aplicar(cuenta, dto);
            await _context.SaveChangesAsync();
            return Mapear(cuenta);
        }

        public async Task<bool> EliminarCuentaAsync(int usuarioId, Guid id)
        {
            // Los ingresos y gastos de la cuenta se conservan sin cuenta (ON DELETE SET NULL).
            return await _context.EmpresaCuentas
                .Where(c => c.CuentaId == id && c.UsuarioId == usuarioId)
                .ExecuteDeleteAsync() > 0;
        }

        public Task<EmpresaResultadoDto> CrearIngresoAsync(int usuarioId, EmpresaIngresoGuardarDto dto) => EnTransaccionAsync(async () =>
        {
            await ValidarLimiteAsync(_context.EmpresaIngresos.CountAsync(i => i.UsuarioId == usuarioId), "ingresos");
            await ValidarCuentaAsync(usuarioId, dto.CuentaId);

            var ingreso = new EmpresaIngreso { IngresoId = await IdNuevoAsync(_context.EmpresaIngresos, dto.Id), UsuarioId = usuarioId, FechaCreacion = Ahora() };
            Aplicar(ingreso, dto);
            _context.EmpresaIngresos.Add(ingreso);
            await _context.SaveChangesAsync();
            await AjustarSaldoAsync(usuarioId, ingreso.CuentaId, Efecto(ingreso));

            return new EmpresaResultadoDto { Ingreso = Mapear(ingreso), Cuentas = await CuentasAsync(usuarioId) };
        });

        public Task<EmpresaResultadoDto?> ActualizarIngresoAsync(int usuarioId, Guid id, EmpresaIngresoGuardarDto dto) => EnTransaccionAsync(async () =>
        {
            var ingreso = await _context.EmpresaIngresos.FirstOrDefaultAsync(i => i.IngresoId == id && i.UsuarioId == usuarioId);
            if (ingreso is null)
                return null;
            await ValidarCuentaAsync(usuarioId, dto.CuentaId);

            await AjustarSaldoAsync(usuarioId, ingreso.CuentaId, -Efecto(ingreso));
            Aplicar(ingreso, dto);
            await _context.SaveChangesAsync();
            await AjustarSaldoAsync(usuarioId, ingreso.CuentaId, Efecto(ingreso));

            return new EmpresaResultadoDto { Ingreso = Mapear(ingreso), Cuentas = await CuentasAsync(usuarioId) };
        });

        public Task<EmpresaResultadoDto?> EliminarIngresoAsync(int usuarioId, Guid id) => EnTransaccionAsync(async () =>
        {
            var ingreso = await _context.EmpresaIngresos.FirstOrDefaultAsync(i => i.IngresoId == id && i.UsuarioId == usuarioId);
            if (ingreso is null)
                return null;

            await AjustarSaldoAsync(usuarioId, ingreso.CuentaId, -Efecto(ingreso));
            _context.EmpresaIngresos.Remove(ingreso);
            await _context.SaveChangesAsync();

            return new EmpresaResultadoDto { Cuentas = await CuentasAsync(usuarioId) };
        });

        public Task<EmpresaResultadoDto> CrearGastoAsync(int usuarioId, EmpresaGastoGuardarDto dto) => EnTransaccionAsync(async () =>
        {
            await ValidarLimiteAsync(_context.EmpresaGastos.CountAsync(g => g.UsuarioId == usuarioId), "gastos");
            await ValidarCuentaAsync(usuarioId, dto.CuentaId);

            var gasto = new EmpresaGasto { GastoId = await IdNuevoAsync(_context.EmpresaGastos, dto.Id), UsuarioId = usuarioId, FechaCreacion = Ahora() };
            Aplicar(gasto, dto);
            _context.EmpresaGastos.Add(gasto);
            await _context.SaveChangesAsync();
            await AjustarSaldoAsync(usuarioId, gasto.CuentaId, -gasto.Monto);

            return new EmpresaResultadoDto { Gasto = Mapear(gasto), Cuentas = await CuentasAsync(usuarioId) };
        });

        public Task<EmpresaResultadoDto?> ActualizarGastoAsync(int usuarioId, Guid id, EmpresaGastoGuardarDto dto) => EnTransaccionAsync(async () =>
        {
            var gasto = await _context.EmpresaGastos.FirstOrDefaultAsync(g => g.GastoId == id && g.UsuarioId == usuarioId);
            if (gasto is null)
                return null;
            await ValidarCuentaAsync(usuarioId, dto.CuentaId);

            await AjustarSaldoAsync(usuarioId, gasto.CuentaId, gasto.Monto);
            Aplicar(gasto, dto);
            await _context.SaveChangesAsync();
            await AjustarSaldoAsync(usuarioId, gasto.CuentaId, -gasto.Monto);

            return new EmpresaResultadoDto { Gasto = Mapear(gasto), Cuentas = await CuentasAsync(usuarioId) };
        });

        public Task<EmpresaResultadoDto?> EliminarGastoAsync(int usuarioId, Guid id) => EnTransaccionAsync(async () =>
        {
            var gasto = await _context.EmpresaGastos.FirstOrDefaultAsync(g => g.GastoId == id && g.UsuarioId == usuarioId);
            if (gasto is null)
                return null;

            await AjustarSaldoAsync(usuarioId, gasto.CuentaId, gasto.Monto);
            _context.EmpresaGastos.Remove(gasto);
            await _context.SaveChangesAsync();

            return new EmpresaResultadoDto { Cuentas = await CuentasAsync(usuarioId) };
        });

        public Task<EmpresaFacturaDto> CrearFacturaAsync(int usuarioId, EmpresaFacturaGuardarDto dto) => EnTransaccionAsync(async () =>
        {
            await ValidarLimiteAsync(_context.EmpresaFacturas.CountAsync(f => f.UsuarioId == usuarioId), "facturas");

            // El consecutivo sale del máximo y no del conteo: así no se repite un número tras borrar facturas.
            var ultimo = await _context.EmpresaFacturas
                .Where(f => f.UsuarioId == usuarioId)
                .MaxAsync(f => (int?)f.Consecutivo) ?? 0;

            var factura = new EmpresaFactura
            {
                FacturaId = await IdNuevoAsync(_context.EmpresaFacturas, dto.Id),
                UsuarioId = usuarioId,
                Consecutivo = ultimo + 1,
                FechaCreacion = Ahora(),
            };
            Aplicar(factura, dto);
            _context.EmpresaFacturas.Add(factura);
            await _context.SaveChangesAsync();
            return Mapear(factura);
        });

        public async Task<EmpresaFacturaDto?> ActualizarFacturaAsync(int usuarioId, Guid id, EmpresaFacturaGuardarDto dto)
        {
            var factura = await _context.EmpresaFacturas.FirstOrDefaultAsync(f => f.FacturaId == id && f.UsuarioId == usuarioId);
            if (factura is null)
                return null;

            Aplicar(factura, dto);
            await _context.SaveChangesAsync();
            return Mapear(factura);
        }

        public async Task<bool> EliminarFacturaAsync(int usuarioId, Guid id)
        {
            return await _context.EmpresaFacturas
                .Where(f => f.FacturaId == id && f.UsuarioId == usuarioId)
                .ExecuteDeleteAsync() > 0;
        }

        public Task<EmpresaResultadoDto?> PagarFacturaAsync(int usuarioId, Guid id, Guid? cuentaId, Guid? ingresoId) => EnTransaccionAsync(async () =>
        {
            var factura = await _context.EmpresaFacturas.FirstOrDefaultAsync(f => f.FacturaId == id && f.UsuarioId == usuarioId);
            if (factura is null)
                return null;
            if (factura.Estado == Pagada)
                throw new ReglaNegocioException("La factura ya está pagada");
            await ValidarCuentaAsync(usuarioId, cuentaId);

            var concepto = $"Factura {Numero(factura)} – {factura.Concepto}";
            var ingreso = new EmpresaIngreso
            {
                IngresoId = await IdNuevoAsync(_context.EmpresaIngresos, ingresoId),
                UsuarioId = usuarioId,
                Fecha = HoyEnColombia(),
                Cliente = factura.Cliente,
                Concepto = concepto.Length > 300 ? concepto[..300] : concepto,
                Monto = factura.Monto,
                Estado = Cobrado,
                CuentaId = cuentaId,
                FechaCreacion = Ahora(),
            };
            _context.EmpresaIngresos.Add(ingreso);
            factura.Estado = Pagada;
            factura.IngresoId = ingreso.IngresoId;
            await _context.SaveChangesAsync();
            await AjustarSaldoAsync(usuarioId, cuentaId, factura.Monto);

            return new EmpresaResultadoDto
            {
                Factura = Mapear(factura),
                Ingreso = Mapear(ingreso),
                Cuentas = await CuentasAsync(usuarioId),
            };
        });

        /// <summary>
        /// Con EnableRetryOnFailure una transacción manual debe ejecutarse dentro de la estrategia de
        /// reintento. Se limpia el rastreo en cada intento para no repetir inserciones de uno fallido.
        /// </summary>
        private Task<T> EnTransaccionAsync<T>(Func<Task<T>> operacion)
        {
            var estrategia = _context.Database.CreateExecutionStrategy();
            return estrategia.ExecuteAsync(async () =>
            {
                _context.ChangeTracker.Clear();
                await using var transaccion = await _context.Database.BeginTransactionAsync();
                var resultado = await operacion();
                await transaccion.CommitAsync();
                return resultado;
            });
        }

        /// <summary>Suma en la base, no en memoria, para que dos peticiones simultáneas no se pisen.</summary>
        private async Task AjustarSaldoAsync(int usuarioId, Guid? cuentaId, decimal diferencia)
        {
            if (cuentaId is null || diferencia == 0)
                return;

            await _context.EmpresaCuentas
                .Where(c => c.CuentaId == cuentaId && c.UsuarioId == usuarioId)
                .ExecuteUpdateAsync(set => set.SetProperty(c => c.Saldo, c => c.Saldo + diferencia));
        }

        /// <summary>
        /// El cliente puede proponer el identificador para mostrar el registro sin esperar la respuesta.
        /// La clave es global: uno ya usado, por cualquier usuario, se rechaza.
        /// </summary>
        private static async Task<Guid> IdNuevoAsync<T>(DbSet<T> tabla, Guid? propuesto) where T : class
        {
            if (propuesto is null || propuesto == Guid.Empty)
                return Guid.NewGuid();
            if (await tabla.FindAsync(propuesto.Value) is not null)
                throw new ReglaNegocioException("El registro ya existe");
            return propuesto.Value;
        }

        private async Task ValidarCuentaAsync(int usuarioId, Guid? cuentaId)
        {
            if (cuentaId is not null &&
                !await _context.EmpresaCuentas.AnyAsync(c => c.CuentaId == cuentaId && c.UsuarioId == usuarioId))
            {
                throw new ReglaNegocioException("La cuenta seleccionada no existe");
            }
        }

        private static async Task ValidarLimiteAsync(Task<int> conteo, string nombre)
        {
            if (await conteo >= MaxRegistrosPorTipo)
                throw new ReglaNegocioException($"Límite de {MaxRegistrosPorTipo} {nombre} alcanzado");
        }

        private async Task<List<EmpresaCuentaDto>> CuentasAsync(int usuarioId)
        {
            return (await _context.EmpresaCuentas.AsNoTracking()
                .Where(c => c.UsuarioId == usuarioId)
                .OrderBy(c => c.FechaCreacion)
                .ToListAsync()).Select(Mapear).ToList();
        }

        /// <summary>Solo un ingreso cobrado suma al saldo de su cuenta.</summary>
        private static decimal Efecto(EmpresaIngreso ingreso) => ingreso.Estado == Cobrado ? ingreso.Monto : 0;

        private static DateTime Ahora() => DateTime.SpecifyKind(DateTime.UtcNow, DateTimeKind.Unspecified);

        /// <summary>Colombia es UTC-5 todo el año; con la fecha UTC un pago hecho de noche quedaría en el día siguiente.</summary>
        private static DateOnly HoyEnColombia() => DateOnly.FromDateTime(DateTime.UtcNow.AddHours(-5));

        private static string Numero(EmpresaFactura factura) => $"#{factura.Consecutivo:D4}";

        private static int ConsecutivoDe(string? numero)
        {
            var digitos = Regex.Replace(numero ?? "", "[^0-9]", "");
            return digitos.Length is > 0 and <= 9 ? int.Parse(digitos) : 0;
        }

        private static string Texto(string? valor) => valor?.Trim() ?? "";

        private static void Aplicar(EmpresaCuenta cuenta, EmpresaCuentaGuardarDto dto)
        {
            cuenta.Nombre = Texto(dto.Nombre);
            cuenta.Banco = Texto(dto.Banco);
            cuenta.Saldo = dto.Saldo;
            cuenta.Tipo = dto.Tipo;
        }

        private static void Aplicar(EmpresaIngreso ingreso, EmpresaIngresoGuardarDto dto)
        {
            ingreso.Fecha = dto.Fecha!.Value;
            ingreso.Cliente = Texto(dto.Cliente);
            ingreso.Concepto = Texto(dto.Concepto);
            ingreso.Monto = dto.Monto;
            ingreso.Estado = dto.Estado;
            ingreso.CuentaId = dto.CuentaId;
        }

        private static void Aplicar(EmpresaGasto gasto, EmpresaGastoGuardarDto dto)
        {
            gasto.Fecha = dto.Fecha!.Value;
            gasto.Proveedor = Texto(dto.Proveedor);
            gasto.Concepto = Texto(dto.Concepto);
            gasto.Monto = dto.Monto;
            gasto.Categoria = dto.Categoria;
            gasto.CuentaId = dto.CuentaId;
        }

        private static void Aplicar(EmpresaFactura factura, EmpresaFacturaGuardarDto dto)
        {
            factura.Cliente = Texto(dto.Cliente);
            factura.Concepto = Texto(dto.Concepto);
            factura.Monto = dto.Monto;
            factura.Fecha = dto.Fecha!.Value;
            factura.Vencimiento = dto.Vencimiento!.Value;
            factura.Estado = dto.Estado;
        }

        private static void Aplicar(EmpresaConfiguracion configuracion, EmpresaConfiguracionDto dto)
        {
            configuracion.Nombre = Texto(dto.Negocio.Nombre);
            configuracion.Tipo = Texto(dto.Negocio.Tipo);
            configuracion.IdentificacionFiscal = Texto(dto.Negocio.Rfc);
            configuracion.Pais = Texto(dto.Negocio.Pais);
            configuracion.Ciudad = Texto(dto.Negocio.Ciudad);
            configuracion.Telefono = Texto(dto.Negocio.Tel);
            configuracion.SitioWeb = Texto(dto.Negocio.Web);
            configuracion.Correo = Texto(dto.Negocio.Correo);
            configuracion.Descripcion = Texto(dto.Negocio.Desc);
            configuracion.Moneda = dto.Moneda.MonedaSel;
            configuracion.Locale = dto.Moneda.LocaleSel;
            configuracion.MostrarCentavos = dto.Moneda.ShowCents;
            configuracion.MostrarSimbolo = dto.Moneda.ShowSymbol;
            configuracion.FechaActualizacion = Ahora();
        }

        private static EmpresaCuentaDto Mapear(EmpresaCuenta cuenta) => new()
        {
            Id = cuenta.CuentaId,
            Nombre = cuenta.Nombre,
            Banco = cuenta.Banco ?? "",
            Saldo = cuenta.Saldo,
            Tipo = cuenta.Tipo,
            CreatedAt = cuenta.FechaCreacion,
        };

        private static EmpresaIngresoDto Mapear(EmpresaIngreso ingreso) => new()
        {
            Id = ingreso.IngresoId,
            Fecha = ingreso.Fecha,
            Cliente = ingreso.Cliente,
            Concepto = ingreso.Concepto,
            Monto = ingreso.Monto,
            Estado = ingreso.Estado,
            CuentaId = ingreso.CuentaId,
        };

        private static EmpresaGastoDto Mapear(EmpresaGasto gasto) => new()
        {
            Id = gasto.GastoId,
            Fecha = gasto.Fecha,
            Proveedor = gasto.Proveedor,
            Concepto = gasto.Concepto,
            Monto = gasto.Monto,
            Categoria = gasto.Categoria,
            CuentaId = gasto.CuentaId,
        };

        private static EmpresaFacturaDto Mapear(EmpresaFactura factura) => new()
        {
            Id = factura.FacturaId,
            Numero = Numero(factura),
            Cliente = factura.Cliente,
            Concepto = factura.Concepto,
            Monto = factura.Monto,
            Fecha = factura.Fecha,
            Vencimiento = factura.Vencimiento,
            Estado = factura.Estado,
            IngresoId = factura.IngresoId,
        };

        private static EmpresaConfiguracionDto Mapear(EmpresaConfiguracion configuracion) => new()
        {
            Negocio = new EmpresaNegocioDto
            {
                Nombre = configuracion.Nombre,
                Tipo = configuracion.Tipo,
                Rfc = configuracion.IdentificacionFiscal,
                Pais = configuracion.Pais,
                Ciudad = configuracion.Ciudad,
                Tel = configuracion.Telefono,
                Web = configuracion.SitioWeb,
                Correo = configuracion.Correo,
                Desc = configuracion.Descripcion,
            },
            Moneda = new EmpresaMonedaDto
            {
                MonedaSel = configuracion.Moneda,
                LocaleSel = configuracion.Locale,
                ShowCents = configuracion.MostrarCentavos,
                ShowSymbol = configuracion.MostrarSimbolo,
            },
        };
    }
}
