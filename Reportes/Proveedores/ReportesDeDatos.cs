using System.Globalization;
using HoneyBack.Models;
using HoneyBack.Servicios;
using Microsoft.EntityFrameworkCore;

namespace HoneyBack.Reportes.Proveedores;

internal static class ReporteBase
{
    // ponytail: hora de Colombia fija; leer la zona horaria del usuario si la app se usa fuera del país.
    public static DateTime Ahora() => DateTime.UtcNow.AddHours(-5);

    public static async Task<ReporteDocumento> NuevoAsync(HoneyBalanceDbContext db, int usuarioId, string clave, string titulo)
    {
        var nombre = await db.Usuarios.Where(u => u.UsuarioId == usuarioId).Select(u => u.NombreCompleto).FirstAsync();
        var moneda = await db.ConfiguracionesUsuarios.Where(c => c.UsuarioId == usuarioId).Select(c => c.MonedaPreferida).FirstOrDefaultAsync();
        return new ReporteDocumento
        {
            Clave = clave,
            Titulo = titulo,
            Usuario = nombre,
            Moneda = string.IsNullOrWhiteSpace(moneda) ? "COP" : moneda,
            Generado = Ahora(),
        };
    }

    /// <summary>Sin fechas, el periodo son los últimos <paramref name="meses"/> meses completos hasta el mes actual.</summary>
    public static (DateOnly Desde, DateOnly Hasta) Periodo(ReporteFiltro filtro, int meses)
    {
        var hoy = DateOnly.FromDateTime(Ahora());
        var hasta = filtro.Hasta ?? new DateOnly(hoy.Year, hoy.Month, 1).AddMonths(1).AddDays(-1);
        var desde = filtro.Desde ?? new DateOnly(hasta.Year, hasta.Month, 1).AddMonths(1 - meses);
        if (desde > hasta) throw new ReglaNegocioException("La fecha inicial no puede ser posterior a la final");
        if (hasta.Year - desde.Year > 20) throw new ReglaNegocioException("El periodo no puede superar 20 años");
        return (desde, hasta);
    }

    public static void AplicarPeriodo(ReporteDocumento d, DateOnly desde, DateOnly hasta)
    {
        d.Periodo = $"{desde.ToString("dd/MM/yyyy", ReporteFormato.Cultura)} a {hasta.ToString("dd/MM/yyyy", ReporteFormato.Cultura)}";
        var inicio = desde.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        var fin = hasta.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        d.SufijoArchivo = inicio == fin ? inicio : $"{inicio}_{fin}";
    }

    public static decimal Fraccion(decimal parte, decimal total) => total == 0 ? 0 : Math.Round(parte / total, 4);
}

public class TransaccionesReporte(HoneyBalanceDbContext db) : IReporteProveedor
{
    public string Tipo => "transacciones";

    public async Task<ReporteDocumento?> GenerarAsync(ReporteFiltro filtro)
    {
        var (desde, hasta) = ReporteBase.Periodo(filtro, 1);
        var d = await ReporteBase.NuevoAsync(db, filtro.UsuarioId, Tipo, "Transacciones");
        ReporteBase.AplicarPeriodo(d, desde, hasta);
        await AgregarAsync(db, d, filtro.UsuarioId, desde, hasta);
        return d;
    }

    internal static async Task AgregarAsync(HoneyBalanceDbContext db, ReporteDocumento d, int usuarioId, DateOnly? desde, DateOnly? hasta)
    {
        var consulta = db.Transacciones.AsNoTracking().Where(t => t.UsuarioId == usuarioId);
        if (desde is not null) consulta = consulta.Where(t => t.Fecha >= desde);
        if (hasta is not null) consulta = consulta.Where(t => t.Fecha <= hasta);

        var filas = await consulta
            .OrderByDescending(t => t.Fecha).ThenByDescending(t => t.TransaccionId)
            .Take(ReporteFormato.MaxFilas)
            .Select(t => new { t.Fecha, t.Nombre, Categoria = t.Categoria ?? "Sin categoría", EsIngreso = t.Tipo == TipoTransaccion.Ingreso, t.Monto })
            .ToListAsync();
        if (filas.Count == ReporteFormato.MaxFilas)
            d.Nota = $"El reporte incluye las {ReporteFormato.MaxFilas:N0} transacciones más recientes del periodo.";

        var ingresos = filas.Where(f => f.EsIngreso).Sum(f => f.Monto);
        var gastos = filas.Where(f => !f.EsIngreso).Sum(f => f.Monto);
        d.Indicadores.Add(new("Ingresos", ingresos));
        d.Indicadores.Add(new("Gastos", gastos));
        d.Indicadores.Add(new("Balance", ingresos - gastos));
        d.Indicadores.Add(new("Tasa de ahorro", ReporteBase.Fraccion(ingresos - gastos, ingresos), TipoDato.Porcentaje));

        d.Secciones.Add(new("Transacciones",
            new ReporteColumna[]
            {
                new("Fecha", TipoDato.Fecha), new("Descripción"), new("Categoría"),
                new("Ingreso", TipoDato.Moneda, Sumar: true), new("Gasto", TipoDato.Moneda, Sumar: true),
            },
            filas.Select(f => new object?[] { f.Fecha, f.Nombre, f.Categoria, f.EsIngreso ? f.Monto : null, f.EsIngreso ? null : f.Monto }).ToList()));

        d.Secciones.Add(new("Por categoría",
            new ReporteColumna[] { new("Categoría"), new("Ingresos", TipoDato.Moneda, Sumar: true), new("Gastos", TipoDato.Moneda, Sumar: true) },
            filas.GroupBy(f => f.Categoria)
                .OrderByDescending(g => g.Sum(f => f.Monto))
                .Select(g => new object?[] { g.Key, g.Where(f => f.EsIngreso).Sum(f => f.Monto), g.Where(f => !f.EsIngreso).Sum(f => f.Monto) })
                .ToList()));
    }
}

public class ResumenMensualReporte(HoneyBalanceDbContext db) : IReporteProveedor
{
    public string Tipo => "resumen-mensual";

    public async Task<ReporteDocumento?> GenerarAsync(ReporteFiltro filtro)
    {
        var (desde, hasta) = ReporteBase.Periodo(filtro, 12);
        var d = await ReporteBase.NuevoAsync(db, filtro.UsuarioId, Tipo, "Resumen mensual");
        ReporteBase.AplicarPeriodo(d, desde, hasta);

        var totales = await db.Transacciones.AsNoTracking()
            .Where(t => t.UsuarioId == filtro.UsuarioId && t.Fecha >= desde && t.Fecha <= hasta)
            .GroupBy(t => new { t.Fecha.Year, t.Fecha.Month, EsIngreso = t.Tipo == TipoTransaccion.Ingreso })
            .Select(g => new { g.Key.Year, g.Key.Month, g.Key.EsIngreso, Total = g.Sum(t => t.Monto) })
            .ToListAsync();

        var filas = new List<object?[]>();
        for (var mes = new DateOnly(desde.Year, desde.Month, 1); mes <= hasta; mes = mes.AddMonths(1))
        {
            var ingresos = totales.Where(t => t.Year == mes.Year && t.Month == mes.Month && t.EsIngreso).Sum(t => t.Total);
            var gastos = totales.Where(t => t.Year == mes.Year && t.Month == mes.Month && !t.EsIngreso).Sum(t => t.Total);
            filas.Add(new object?[] { mes.ToString("MMMM yyyy", ReporteFormato.Cultura), ingresos, gastos, ingresos - gastos, ReporteBase.Fraccion(ingresos - gastos, ingresos) });
            d.Evolucion.Add(new(mes.ToString("MMM yy", ReporteFormato.Cultura), ingresos, gastos));
        }

        var totalIngresos = totales.Where(t => t.EsIngreso).Sum(t => t.Total);
        var totalGastos = totales.Where(t => !t.EsIngreso).Sum(t => t.Total);
        d.Indicadores.Add(new("Ingresos", totalIngresos));
        d.Indicadores.Add(new("Gastos", totalGastos));
        d.Indicadores.Add(new("Balance", totalIngresos - totalGastos));
        d.Indicadores.Add(new("Tasa de ahorro", ReporteBase.Fraccion(totalIngresos - totalGastos, totalIngresos), TipoDato.Porcentaje));

        d.Secciones.Add(new("Meses",
            new ReporteColumna[]
            {
                new("Mes"), new("Ingresos", TipoDato.Moneda, Sumar: true), new("Gastos", TipoDato.Moneda, Sumar: true),
                new("Balance", TipoDato.Moneda, Sumar: true), new("Tasa de ahorro", TipoDato.Porcentaje),
            },
            filas));
        return d;
    }
}

public class MetasReporte(HoneyBalanceDbContext db) : IReporteProveedor
{
    public string Tipo => "metas";

    public async Task<ReporteDocumento?> GenerarAsync(ReporteFiltro filtro)
    {
        var d = await ReporteBase.NuevoAsync(db, filtro.UsuarioId, Tipo, "Metas de ahorro");
        await AgregarAsync(db, d, filtro.UsuarioId);
        return d;
    }

    internal static async Task AgregarAsync(HoneyBalanceDbContext db, ReporteDocumento d, int usuarioId)
    {
        var metas = await db.MetasAhorros.AsNoTracking()
            .Where(m => m.UsuarioId == usuarioId)
            .OrderBy(m => m.Completada == true).ThenBy(m => m.FechaObjetivo)
            .Take(ReporteFormato.MaxFilas)
            .Select(m => new { m.Nombre, m.Categoria, m.MontoObjetivo, Ahorrado = m.MontoActual ?? 0, m.FechaInicio, m.FechaObjetivo, Completada = m.Completada == true, Activa = m.Activa != false })
            .ToListAsync();

        var objetivo = metas.Sum(m => m.MontoObjetivo);
        var ahorrado = metas.Sum(m => m.Ahorrado);
        d.Indicadores.Add(new("Metas activas", metas.Count(m => m.Activa && !m.Completada), TipoDato.Numero));
        d.Indicadores.Add(new("Objetivo total", objetivo));
        d.Indicadores.Add(new("Ahorrado en metas", ahorrado));
        d.Indicadores.Add(new("Avance de las metas", ReporteBase.Fraccion(ahorrado, objetivo), TipoDato.Porcentaje));

        d.Secciones.Add(new("Metas",
            new ReporteColumna[]
            {
                new("Meta"), new("Categoría"), new("Objetivo", TipoDato.Moneda, Sumar: true), new("Ahorrado", TipoDato.Moneda, Sumar: true),
                new("Avance", TipoDato.Porcentaje), new("Inicio", TipoDato.Fecha), new("Fecha objetivo", TipoDato.Fecha), new("Estado"),
            },
            metas.Select(m => new object?[]
            {
                m.Nombre, m.Categoria, m.MontoObjetivo, m.Ahorrado, ReporteBase.Fraccion(m.Ahorrado, m.MontoObjetivo),
                m.FechaInicio, m.FechaObjetivo, m.Completada ? "Completada" : m.Activa ? "Activa" : "Pausada",
            }).ToList()));
    }
}

public class EmpresaReporte(HoneyBalanceDbContext db) : IReporteProveedor
{
    public string Tipo => "empresa";

    public async Task<ReporteDocumento?> GenerarAsync(ReporteFiltro filtro)
    {
        var (desde, hasta) = ReporteBase.Periodo(filtro, 1);
        var d = await ReporteBase.NuevoAsync(db, filtro.UsuarioId, Tipo, "Reporte de empresa");
        ReporteBase.AplicarPeriodo(d, desde, hasta);

        var negocio = await db.EmpresaConfiguraciones.AsNoTracking()
            .Where(c => c.UsuarioId == filtro.UsuarioId).Select(c => new { c.Nombre, c.Moneda }).FirstOrDefaultAsync();
        if (!string.IsNullOrWhiteSpace(negocio?.Nombre)) d.Subtitulo = negocio.Nombre;
        if (!string.IsNullOrWhiteSpace(negocio?.Moneda)) d.Moneda = negocio.Moneda;

        await AgregarAsync(db, d, filtro.UsuarioId, desde, hasta, d.Moneda, conIndicadores: true);
        return d;
    }

    internal static async Task AgregarAsync(HoneyBalanceDbContext db, ReporteDocumento d, int usuarioId, DateOnly? desde, DateOnly? hasta, string moneda, bool conIndicadores)
    {
        var cuentas = await db.EmpresaCuentas.AsNoTracking().Where(c => c.UsuarioId == usuarioId).OrderBy(c => c.Nombre).ToListAsync();
        var nombres = cuentas.ToDictionary(c => c.CuentaId, c => c.Nombre);
        string Cuenta(Guid? id) => id is Guid g && nombres.TryGetValue(g, out var nombre) ? nombre : "";

        var ingresos = await db.EmpresaIngresos.AsNoTracking()
            .Where(i => i.UsuarioId == usuarioId && (desde == null || i.Fecha >= desde) && (hasta == null || i.Fecha <= hasta))
            .OrderByDescending(i => i.Fecha).Take(ReporteFormato.MaxFilas).ToListAsync();
        var gastos = await db.EmpresaGastos.AsNoTracking()
            .Where(g => g.UsuarioId == usuarioId && (desde == null || g.Fecha >= desde) && (hasta == null || g.Fecha <= hasta))
            .OrderByDescending(g => g.Fecha).Take(ReporteFormato.MaxFilas).ToListAsync();
        var facturas = await db.EmpresaFacturas.AsNoTracking()
            .Where(f => f.UsuarioId == usuarioId && (desde == null || f.Fecha >= desde) && (hasta == null || f.Fecha <= hasta))
            .OrderByDescending(f => f.Consecutivo).Take(ReporteFormato.MaxFilas).ToListAsync();

        if (conIndicadores)
        {
            var cobrado = ingresos.Where(i => i.Estado == "cobrado").Sum(i => i.Monto);
            var totalGastos = gastos.Sum(g => g.Monto);
            d.Indicadores.Add(new("Ingresos cobrados", cobrado));
            d.Indicadores.Add(new("Gastos", totalGastos));
            d.Indicadores.Add(new("Utilidad", cobrado - totalGastos));
            d.Indicadores.Add(new("Margen", ReporteBase.Fraccion(cobrado - totalGastos, cobrado), TipoDato.Porcentaje));
            d.Indicadores.Add(new("Por cobrar", ingresos.Where(i => i.Estado == "pendiente").Sum(i => i.Monto)));
            d.Indicadores.Add(new("Disponible en cuentas", cuentas.Sum(c => c.Saldo)));
        }

        decimal? Si(bool condicion, decimal monto) => condicion ? monto : null;

        d.Secciones.Add(new("Cuentas",
            new ReporteColumna[] { new("Cuenta"), new("Banco"), new("Tipo"), new("Saldo", TipoDato.Moneda, Sumar: true) },
            cuentas.Select(c => new object?[] { c.Nombre, c.Banco, c.Tipo, c.Saldo }).ToList(), moneda));

        d.Secciones.Add(new("Ingresos",
            new ReporteColumna[]
            {
                new("Fecha", TipoDato.Fecha), new("Cliente"), new("Concepto"), new("Cuenta"),
                new("Cobrado", TipoDato.Moneda, Sumar: true), new("Pendiente", TipoDato.Moneda, Sumar: true), new("Cancelado", TipoDato.Moneda, Sumar: true),
            },
            ingresos.Select(i => new object?[]
            {
                i.Fecha, i.Cliente, i.Concepto, Cuenta(i.CuentaId),
                Si(i.Estado == "cobrado", i.Monto), Si(i.Estado == "pendiente", i.Monto), Si(i.Estado == "cancelado", i.Monto),
            }).ToList(), moneda));

        d.Secciones.Add(new("Gastos",
            new ReporteColumna[]
            {
                new("Fecha", TipoDato.Fecha), new("Proveedor"), new("Concepto"), new("Categoría"), new("Cuenta"), new("Monto", TipoDato.Moneda, Sumar: true),
            },
            gastos.Select(g => new object?[] { g.Fecha, g.Proveedor, g.Concepto, g.Categoria, Cuenta(g.CuentaId), g.Monto }).ToList(), moneda));

        d.Secciones.Add(new("Facturas",
            new ReporteColumna[]
            {
                new("Número"), new("Cliente"), new("Concepto"), new("Fecha", TipoDato.Fecha), new("Vencimiento", TipoDato.Fecha),
                new("Estado"), new("Monto", TipoDato.Moneda, Sumar: true),
            },
            facturas.Select(f => new object?[] { $"#{f.Consecutivo:0000}", f.Cliente, f.Concepto, f.Fecha, f.Vencimiento, f.Estado, f.Monto }).ToList(), moneda));
    }
}

public class DatosUsuarioReporte(HoneyBalanceDbContext db) : IReporteProveedor
{
    public string Tipo => "datos";

    public async Task<ReporteDocumento?> GenerarAsync(ReporteFiltro filtro)
    {
        var d = await ReporteBase.NuevoAsync(db, filtro.UsuarioId, Tipo, "Mis datos");
        d.Subtitulo = "Exportación completa de la cuenta";
        d.SufijoArchivo = d.Generado.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        var usuario = await db.Usuarios.AsNoTracking().Where(u => u.UsuarioId == filtro.UsuarioId)
            .Select(u => new { u.NombreCompleto, u.Email, u.Telefono, u.FechaRegistro }).FirstAsync();
        var preferencias = await db.ConfiguracionesUsuarios.AsNoTracking().Where(c => c.UsuarioId == filtro.UsuarioId)
            .Select(c => new { c.Tema, c.Idioma, c.Timezone, c.FormatoFecha }).FirstOrDefaultAsync();

        d.Secciones.Add(new("Perfil", new ReporteColumna[] { new("Dato"), new("Valor") }, new List<object?[]>
        {
            new object?[] { "Nombre", usuario.NombreCompleto },
            new object?[] { "Correo", usuario.Email },
            new object?[] { "Teléfono", usuario.Telefono },
            new object?[] { "Fecha de registro", usuario.FechaRegistro.ToString("dd/MM/yyyy", ReporteFormato.Cultura) },
            new object?[] { "Moneda", d.Moneda },
            new object?[] { "Tema", preferencias?.Tema },
            new object?[] { "Idioma", preferencias?.Idioma },
            new object?[] { "Zona horaria", preferencias?.Timezone },
            new object?[] { "Formato de fecha", preferencias?.FormatoFecha },
        }));

        await TransaccionesReporte.AgregarAsync(db, d, filtro.UsuarioId, null, null);
        await MetasReporte.AgregarAsync(db, d, filtro.UsuarioId);

        var entornos = await db.EntornosPersonales.AsNoTracking().Where(e => e.UsuarioId == filtro.UsuarioId)
            .OrderBy(e => e.ModuloClave).ThenByDescending(e => e.FechaActualizacion)
            .Select(e => new { e.ModuloClave, e.Titulo, e.ValorPrincipal, e.Etiqueta, e.FechaActualizacion }).ToListAsync();
        d.Secciones.Add(new("Entornos guardados",
            new ReporteColumna[] { new("Módulo"), new("Título"), new("Valor principal"), new("Etiqueta"), new("Actualizado", TipoDato.Fecha) },
            entornos.Select(e => new object?[] { e.ModuloClave, e.Titulo, e.ValorPrincipal, e.Etiqueta, DateOnly.FromDateTime(e.FechaActualizacion) }).ToList()));

        if (await db.EmpresaCuentas.AnyAsync(c => c.UsuarioId == filtro.UsuarioId)
            || await db.EmpresaIngresos.AnyAsync(i => i.UsuarioId == filtro.UsuarioId)
            || await db.EmpresaGastos.AnyAsync(g => g.UsuarioId == filtro.UsuarioId)
            || await db.EmpresaFacturas.AnyAsync(f => f.UsuarioId == filtro.UsuarioId))
        {
            var moneda = await db.EmpresaConfiguraciones.Where(c => c.UsuarioId == filtro.UsuarioId).Select(c => c.Moneda).FirstOrDefaultAsync();
            var inicio = d.Secciones.Count;
            await EmpresaReporte.AgregarAsync(db, d, filtro.UsuarioId, null, null, string.IsNullOrWhiteSpace(moneda) ? "COP" : moneda, conIndicadores: false);
            for (var i = inicio; i < d.Secciones.Count; i++) d.Secciones[i] = d.Secciones[i] with { Titulo = "Empresa - " + d.Secciones[i].Titulo };
        }

        return d;
    }
}
