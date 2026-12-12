using System.Globalization;

namespace HoneyBack.Reportes;

public enum TipoDato { Texto, Moneda, Fecha, Porcentaje, Numero }

public record ReporteColumna(string Titulo, TipoDato Tipo = TipoDato.Texto, bool Sumar = false);

public record ReporteIndicador(string Etiqueta, object? Valor, TipoDato Tipo = TipoDato.Moneda);

public record ReporteSeccion(string Titulo, IReadOnlyList<ReporteColumna> Columnas, IReadOnlyList<object?[]> Filas, string? Moneda = null);

public record ReportePunto(string Etiqueta, decimal Ingresos, decimal Gastos);

/// <summary>
/// Contenido de un reporte sin formato de salida. Los valores viajan con su tipo real
/// (decimal, DateOnly, string) y los porcentajes como fracción: 0,25 es 25 %.
/// </summary>
public class ReporteDocumento
{
    public required string Clave { get; init; }
    public required string Titulo { get; init; }
    public string? Subtitulo { get; set; }
    public string Usuario { get; set; } = "";
    public string? Periodo { get; set; }
    public string? SufijoArchivo { get; set; }
    public DateTime Generado { get; set; }
    public string Moneda { get; set; } = "COP";
    public List<ReporteIndicador> Indicadores { get; } = new();
    public List<ReporteSeccion> Secciones { get; } = new();
    public List<ReportePunto> Evolucion { get; } = new();
    public string? Nota { get; set; }

    public string NombreArchivo(string extension) =>
        $"HoneyBalance-{Clave}{(SufijoArchivo is null ? "" : "-" + SufijoArchivo)}.{extension}";
}

public record ReporteFiltro(int UsuarioId, DateOnly? Desde = null, DateOnly? Hasta = null, int? Id = null);

public interface IReporteProveedor
{
    string Tipo { get; }

    /// <summary>Devuelve null cuando el recurso pedido no existe o no es del usuario.</summary>
    Task<ReporteDocumento?> GenerarAsync(ReporteFiltro filtro);
}

public interface IReporteRenderer
{
    string Formato { get; }
    string ContentType { get; }
    byte[] Renderizar(ReporteDocumento documento);
}

public static class ReporteFormato
{
    public const int MaxFilas = 10_000;

    public static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-CO");

    private static readonly Dictionary<string, string> Simbolos = new(StringComparer.OrdinalIgnoreCase)
    {
        ["COP"] = "$", ["USD"] = "US$", ["EUR"] = "€", ["MXN"] = "MX$", ["ARS"] = "AR$",
    };

    public static string Simbolo(string moneda) => Simbolos.GetValueOrDefault(moneda, moneda.ToUpperInvariant());

    public static int Decimales(string moneda) => moneda.Equals("COP", StringComparison.OrdinalIgnoreCase) ? 0 : 2;

    public static decimal? Numero(object? valor) => valor switch
    {
        decimal d => d,
        int i => i,
        long l => l,
        double x => (decimal)x,
        _ => null,
    };

    public static string Texto(object? valor, TipoDato tipo, string moneda)
    {
        if (valor is DateOnly fecha) return fecha.ToString("dd/MM/yyyy", Cultura);
        if (valor is DateTime instante) return instante.ToString("dd/MM/yyyy", Cultura);
        if (Numero(valor) is not decimal n) return Convert.ToString(valor, Cultura) ?? "";
        return tipo switch
        {
            TipoDato.Moneda => $"{Simbolo(moneda)} {n.ToString("N" + Decimales(moneda), Cultura)}",
            TipoDato.Porcentaje => (n * 100).ToString("0.#", Cultura) + " %",
            _ => n.ToString("#,##0.##", Cultura),
        };
    }
}
