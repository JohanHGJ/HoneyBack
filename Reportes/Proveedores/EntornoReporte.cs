using System.Globalization;
using System.Text.Json;
using HoneyBack.Models;
using Microsoft.EntityFrameworkCore;

namespace HoneyBack.Reportes.Proveedores;

/// <summary>
/// Reporte de una calculadora (entorno). Los resultados los calcula el navegador y llegan como JSON,
/// ya sea guardados en EntornosPersonales o enviados en la petición; aquí solo se les da estructura.
/// </summary>
public class EntornoReporte(HoneyBalanceDbContext db) : IReporteProveedor
{
    private const int MaxFilas = 1_000;

    private static readonly Dictionary<string, (string Titulo, Action<ReporteDocumento, JsonElement> Llenar)> Modulos = new(StringComparer.OrdinalIgnoreCase)
    {
        ["presupuesto"] = ("Presupuesto 50/30/20", Presupuesto),
        ["ahorro-meta"] = ("Calculadora de ahorro", AhorroMeta),
        ["deudas"] = ("Eliminador de deudas", Deudas),
        ["gastos-hormiga"] = ("Gastos hormiga", GastosHormiga),
        ["fondo-emergencia"] = ("Fondo de emergencia", FondoEmergencia),
        ["suscripciones"] = ("Control de suscripciones", Suscripciones),
        ["emp-cotizacion"] = ("Cotización", Cotizacion),
        ["emp-credito"] = ("Simulador de crédito", Credito),
        ["emp-liquidacion"] = ("Liquidación laboral", Liquidacion),
        ["emp-nomina"] = ("Liquidación de nómina", Nomina),
    };

    public string Tipo => "entorno";

    public static bool EsModulo(string clave) => Modulos.ContainsKey(clave);

    public async Task<ReporteDocumento?> GenerarAsync(ReporteFiltro filtro)
    {
        var entorno = await db.EntornosPersonales.AsNoTracking()
            .Where(e => e.EntornoId == filtro.Id && e.UsuarioId == filtro.UsuarioId)
            .Select(e => new { e.ModuloClave, e.Titulo, e.DatosJson })
            .FirstOrDefaultAsync();
        if (entorno is null || !EsModulo(entorno.ModuloClave)) return null;

        JsonDocument datos;
        try { datos = JsonDocument.Parse(entorno.DatosJson); }
        catch (JsonException) { return null; }
        using (datos)
        {
            var d = await DesdeDatosAsync(filtro.UsuarioId, entorno.ModuloClave, datos.RootElement);
            d.Subtitulo ??= entorno.Titulo;
            return d;
        }
    }

    public async Task<ReporteDocumento> DesdeDatosAsync(int usuarioId, string clave, JsonElement datos)
    {
        var (titulo, llenar) = Modulos[clave];
        var d = await ReporteBase.NuevoAsync(db, usuarioId, clave.ToLowerInvariant(), titulo);
        d.SufijoArchivo = d.Generado.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (clave.StartsWith("emp-", StringComparison.OrdinalIgnoreCase))
        {
            var moneda = await db.EmpresaConfiguraciones.Where(c => c.UsuarioId == usuarioId).Select(c => c.Moneda).FirstOrDefaultAsync();
            if (!string.IsNullOrWhiteSpace(moneda)) d.Moneda = moneda;
        }
        if (datos.ValueKind == JsonValueKind.Object) llenar(d, datos);
        return d;
    }

    private static decimal Num(JsonElement e, string propiedad)
    {
        if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(propiedad, out var v)) return 0;
        if (v.ValueKind == JsonValueKind.Number && v.TryGetDecimal(out var n)) return n;
        return v.ValueKind == JsonValueKind.String && decimal.TryParse(v.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var s) ? s : 0;
    }

    private static string Txt(JsonElement e, string propiedad)
    {
        if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(propiedad, out var v)) return "";
        var texto = v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : v.ValueKind == JsonValueKind.Number ? v.GetRawText() : "";
        return texto.Length > 200 ? texto[..200] : texto;
    }

    private static JsonElement Obj(JsonElement e, string propiedad) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(propiedad, out var v) ? v : default;

    private static IEnumerable<JsonElement> Lista(JsonElement e, string propiedad) =>
        Obj(e, propiedad) is { ValueKind: JsonValueKind.Array } lista ? lista.EnumerateArray().Take(MaxFilas) : Enumerable.Empty<JsonElement>();

    private static readonly ReporteColumna[] ConceptoMonto = { new("Concepto"), new("Monto", TipoDato.Moneda, Sumar: true) };

    private static void Presupuesto(ReporteDocumento d, JsonElement j)
    {
        d.Indicadores.Add(new("Ingreso total", Num(j, "ingresoTotal")));
        d.Indicadores.Add(new("Sobrante", Num(j, "sobrante")));
        foreach (var (nombre, clave) in new[] { ("Necesidades (50 %)", "necesidades"), ("Ocio (30 %)", "deseos"), ("Ahorro (20 %)", "ahorro") })
        {
            var grupo = Obj(j, clave);
            if (grupo.ValueKind != JsonValueKind.Object) continue;
            d.Indicadores.Add(new(nombre, Num(grupo, "total")));
            d.Indicadores.Add(new($"Límite de {nombre.Split(' ')[0].ToLowerInvariant()}", Num(grupo, "limite")));
            d.Secciones.Add(new(nombre, new ReporteColumna[] { new("Categoría"), new("Monto", TipoDato.Moneda, Sumar: true) },
                Lista(grupo, "subcategorias").Where(s => Num(s, "monto") > 0).Select(s => new object?[] { Txt(s, "nombre"), Num(s, "monto") }).ToList()));
        }
    }

    private static void AhorroMeta(ReporteDocumento d, JsonElement j)
    {
        var meta = Num(j, "montoMeta");
        if (Txt(j, "nombreMeta") is { Length: > 0 } nombre) d.Subtitulo = "Meta: " + nombre;
        d.Indicadores.Add(new("Meta", meta));
        d.Indicadores.Add(new("Acumulado", Num(j, "ahorroAcumulado")));
        d.Indicadores.Add(new("Avance", ReporteBase.Fraccion(Num(j, "ahorroAcumulado"), meta), TipoDato.Porcentaje));
        d.Indicadores.Add(new("Plazo en meses", Num(j, "plazoMeses"), TipoDato.Numero));
        d.Indicadores.Add(new("Aporte mensual", Num(j, "aporteMensual")));
        d.Indicadores.Add(new("Aporte extra", Num(j, "aporteExtra")));
        d.Indicadores.Add(new("Tasa de rendimiento", Num(j, "tasaRendimiento") / 100, TipoDato.Porcentaje));
        d.Indicadores.Add(new("Interés ganado", Num(j, "interesGanado")));
        d.Indicadores.Add(new("Total proyectado", Num(j, "totalFinalProyectado")));
    }

    private static void Deudas(ReporteDocumento d, JsonElement j)
    {
        var deudas = Lista(j, "deudas").ToList();
        d.Indicadores.Add(new("Deuda total", deudas.Sum(x => Num(x, "saldo"))));
        d.Indicadores.Add(new("Pago extra", Num(j, "pagoExtra")));
        d.Indicadores.Add(new("Total disponible", Num(j, "totalDisponible")));
        d.Secciones.Add(new("Deudas",
            new ReporteColumna[] { new("Nombre"), new("Saldo", TipoDato.Moneda, Sumar: true), new("Pago mínimo", TipoDato.Moneda, Sumar: true) },
            deudas.Select(x => new object?[] { Txt(x, "nombre"), Num(x, "saldo"), Num(x, "pagoMinimo") }).ToList()));

        var avalancha = Obj(j, "avalancha");
        var bolaNieve = Obj(j, "bolaNieve");
        if (avalancha.ValueKind != JsonValueKind.Object || bolaNieve.ValueKind != JsonValueKind.Object) return;
        var mejorAvalancha = Num(avalancha, "totalIntereses") < Num(bolaNieve, "totalIntereses");
        object?[] Estrategia(string nombre, JsonElement e, bool recomendada) =>
            new object?[] { nombre, Num(e, "meses"), Num(e, "totalIntereses"), Num(e, "totalPagado"), recomendada ? "Recomendada" : "" };
        d.Secciones.Add(new("Comparación de estrategias",
            new ReporteColumna[] { new("Estrategia"), new("Meses", TipoDato.Numero), new("Total intereses", TipoDato.Moneda), new("Total pagado", TipoDato.Moneda), new("Resultado") },
            new List<object?[]> { Estrategia("Avalancha", avalancha, mejorAvalancha), Estrategia("Bola de nieve", bolaNieve, !mejorAvalancha) }));
    }

    private static void GastosHormiga(ReporteDocumento d, JsonElement j)
    {
        d.Indicadores.Add(new("Total mensual", Num(j, "totalMensual")));
        d.Indicadores.Add(new("Total anual", Num(j, "totalAnual")));
        d.Indicadores.Add(new("Parte del ingreso", Num(j, "porcentajeIngreso") / 100, TipoDato.Porcentaje));
        var costo = Obj(j, "costoOportunidad");
        if (costo.ValueKind == JsonValueKind.Object)
        {
            d.Indicadores.Add(new("Costo de oportunidad a 5 años", Num(costo, "anos5")));
            d.Indicadores.Add(new("Costo de oportunidad a 10 años", Num(costo, "anos10")));
            d.Indicadores.Add(new("Costo de oportunidad a 20 años", Num(costo, "anos20")));
        }
        d.Secciones.Add(new("Gastos identificados",
            new ReporteColumna[] { new("Gasto"), new("Monto", TipoDato.Moneda), new("Veces por semana", TipoDato.Numero) },
            Lista(j, "presetsActivos").Select(p => new object?[] { Txt(p, "nombre"), Num(p, "montoActual"), Num(p, "frecuenciaActual") })
                .Concat(Lista(j, "gastosCustom").Select(g => new object?[] { Txt(g, "nombre"), Num(g, "monto"), Num(g, "frecuencia") }))
                .ToList()));
    }

    private static void FondoEmergencia(ReporteDocumento d, JsonElement j)
    {
        d.Indicadores.Add(new("Fondo ideal", Num(j, "fondoIdeal")));
        d.Indicadores.Add(new("Ahorro actual", Num(j, "ahorroActual")));
        d.Indicadores.Add(new("Avance", Num(j, "progreso") / 100, TipoDato.Porcentaje));
        d.Indicadores.Add(new("Meses recomendados", Num(j, "mesesRecomendados"), TipoDato.Numero));
        d.Indicadores.Add(new("Gasto mensual", Num(j, "gastoMensual")));
        d.Indicadores.Add(new("Aporte mensual", Num(j, "aporteMensual")));
        d.Indicadores.Add(new("Tasa de rendimiento", Num(j, "tasaRendimiento") / 100, TipoDato.Porcentaje));
        d.Indicadores.Add(new("Dependientes", Num(j, "dependientes"), TipoDato.Numero));
        d.Secciones.Add(new("Perfil de riesgo", new ReporteColumna[] { new("Parámetro"), new("Valor") }, new List<object?[]>
        {
            new object?[] { "Situación laboral", Txt(j, "situacionLaboral") },
            new object?[] { "Estabilidad de ingresos", Txt(j, "estabilidad") },
        }));
    }

    private static void Suscripciones(ReporteDocumento d, JsonElement j)
    {
        d.Indicadores.Add(new("Gasto mensual", Num(j, "totalMensual")));
        d.Indicadores.Add(new("Gasto anual", Num(j, "totalAnual")));
        d.Indicadores.Add(new("Parte del ingreso", Num(j, "porcentajeIngreso") / 100, TipoDato.Porcentaje));
        d.Indicadores.Add(new("Suscripciones activas", Num(j, "cantidadActivas"), TipoDato.Numero));
        d.Secciones.Add(new("Suscripciones",
            new ReporteColumna[] { new("Nombre"), new("Categoría"), new("Frecuencia"), new("Monto", TipoDato.Moneda) },
            Lista(j, "suscripciones").Select(s => new object?[]
            {
                Txt(s, "nombre"), Txt(s, "categoria"), Txt(s, "frecuencia") == "anual" ? "Anual" : "Mensual", Num(s, "monto"),
            }).ToList()));
    }

    private static void Cotizacion(ReporteDocumento d, JsonElement j)
    {
        var resultado = Obj(j, "resultado");
        var numero = Txt(j, "numeroCotizacion");
        var cliente = Txt(j, "clienteNombre");
        var nit = Txt(j, "clienteNit");
        d.Subtitulo = string.Join("  ·  ", new[]
        {
            "N.º " + (numero.Length > 0 ? numero : "001"),
            Txt(j, "emisorNombre") is { Length: > 0 } emisor ? "Emisor: " + emisor : "",
            cliente.Length > 0 ? "Cliente: " + cliente + (nit.Length > 0 ? " (NIT " + nit + ")" : "") : "",
        }.Where(x => x.Length > 0));
        d.Indicadores.Add(new("Subtotal", Num(resultado, "subtotal")));
        d.Indicadores.Add(new("Descuentos", Num(resultado, "totalDescuento")));
        d.Indicadores.Add(new($"IVA ({Num(j, "iva").ToString("0.##", ReporteFormato.Cultura)} %)", Num(resultado, "montoIva")));
        d.Indicadores.Add(new("Total", Num(resultado, "total")));
        d.Secciones.Add(new("Ítems",
            new ReporteColumna[]
            {
                new("Descripción"), new("Cantidad", TipoDato.Numero), new("Precio unitario", TipoDato.Moneda),
                new("Descuento", TipoDato.Porcentaje), new("Total", TipoDato.Moneda, Sumar: true),
            },
            Lista(j, "items").Select(i => new object?[]
            {
                Txt(i, "descripcion"), Num(i, "cantidad"), Num(i, "precioUnitario"), Num(i, "descuento") / 100,
                Num(i, "cantidad") * Num(i, "precioUnitario") * (1 - Num(i, "descuento") / 100),
            }).ToList()));
    }

    private static void Credito(ReporteDocumento d, JsonElement j)
    {
        var resultado = Obj(j, "resultado");
        var entrada = Obj(j, "inp");
        var frances = Txt(entrada, "tipo") == "frances";
        d.Subtitulo = $"Sistema {(frances ? "francés" : "alemán")}  ·  {Num(entrada, "plazo"):0} meses  ·  Tasa {Num(entrada, "tasa").ToString("0.##", ReporteFormato.Cultura)} % {Txt(entrada, "tipoTasa").Replace('_', ' ')}";
        d.Indicadores.Add(new("Capital", Num(entrada, "capital")));
        d.Indicadores.Add(new(frances ? "Cuota fija" : "Primera cuota", Num(resultado, "cuota")));
        d.Indicadores.Add(new("Interés total", Num(resultado, "interesTotal")));
        d.Indicadores.Add(new("Total a pagar", Num(resultado, "montoTotal")));
        d.Secciones.Add(new("Tabla de amortización",
            new ReporteColumna[]
            {
                new("Mes", TipoDato.Numero), new("Cuota", TipoDato.Moneda, Sumar: true), new("Capital", TipoDato.Moneda, Sumar: true),
                new("Interés", TipoDato.Moneda, Sumar: true), new("Saldo", TipoDato.Moneda),
            },
            Lista(resultado, "tabla").Select(f => new object?[] { Num(f, "mes"), Num(f, "cuota"), Num(f, "capital"), Num(f, "interes"), Num(f, "saldo") }).ToList()));
    }

    private static void Liquidacion(ReporteDocumento d, JsonElement j)
    {
        var resultado = Obj(j, "resultado");
        var entrada = Obj(j, "inp");
        d.Subtitulo = $"{(Txt(entrada, "nombre") is { Length: > 0 } nombre ? nombre : "Empleado")}  ·  {Txt(entrada, "motivo").Replace('_', ' ')}";
        d.Indicadores.Add(new("Días laborados", Num(resultado, "diasTrabajados"), TipoDato.Numero));
        d.Indicadores.Add(new("Años trabajados", Math.Round(Num(resultado, "anyosTrabajados"), 2), TipoDato.Numero));
        d.Indicadores.Add(new("Total liquidación", Num(resultado, "total")));
        var filas = new List<object?[]>
        {
            new object?[] { "Cesantías", Num(resultado, "cesantias") },
            new object?[] { "Intereses sobre cesantías (12 %)", Num(resultado, "interesesCesantias") },
            new object?[] { "Prima de servicios", Num(resultado, "prima") },
            new object?[] { "Vacaciones pendientes", Num(resultado, "vacaciones") },
        };
        if (Num(resultado, "indemnizacion") > 0) filas.Add(new object?[] { "Indemnización", Num(resultado, "indemnizacion") });
        d.Secciones.Add(new("Conceptos de liquidación", ConceptoMonto, filas));
    }

    private static void Nomina(ReporteDocumento d, JsonElement j)
    {
        var resultado = Obj(j, "resultado");
        var entrada = Obj(j, "inp");
        d.Subtitulo = string.Join("  ·  ", new[]
        {
            Txt(entrada, "nombre") is { Length: > 0 } nombre ? nombre : "Empleado",
            Txt(entrada, "cargo"),
            Txt(entrada, "tipoContrato") is { Length: > 0 } contrato ? "Contrato " + contrato : "",
        }.Where(x => x.Length > 0));
        d.Indicadores.Add(new("Total devengado", Num(resultado, "devengado")));
        d.Indicadores.Add(new("Total deducciones", Num(resultado, "totalDeducciones")));
        d.Indicadores.Add(new("Neto a pagar", Num(resultado, "neto")));

        List<object?[]> Conceptos(params (string Nombre, decimal Monto, bool Siempre)[] conceptos) =>
            conceptos.Where(c => c.Siempre || c.Monto > 0).Select(c => new object?[] { c.Nombre, c.Monto }).ToList();

        // Las horas extra están dentro del devengado pero el navegador no las guarda por separado.
        var otros = Num(resultado, "devengado") - Num(resultado, "salarioBase") - Num(resultado, "auxilioTransporte") - Num(entrada, "bonos") - Num(entrada, "comisiones");
        d.Secciones.Add(new("Ingresos", ConceptoMonto, Conceptos(
            ("Salario proporcional", Num(resultado, "salarioBase"), true),
            ("Auxilio de transporte", Num(resultado, "auxilioTransporte"), false),
            ("Horas extra y recargos", otros > 1 ? Math.Round(otros) : 0, false),
            ("Bonos", Num(entrada, "bonos"), false),
            ("Comisiones", Num(entrada, "comisiones"), false))));
        d.Secciones.Add(new("Deducciones del empleado", ConceptoMonto, Conceptos(
            ("Salud (4 %)", Num(resultado, "salud"), true),
            ("Pensión (4 %)", Num(resultado, "pension"), true),
            ("Embargo", Num(entrada, "embargo"), false),
            ("Préstamo de la empresa", Num(entrada, "prestamo"), false),
            ("Anticipos", Num(entrada, "anticipos"), false))));
    }
}
