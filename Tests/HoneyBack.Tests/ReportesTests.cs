using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using Xunit;

namespace HoneyBack.Tests;

public class ReportesTests(Fabrica fabrica) : IClassFixture<Fabrica>
{
    private const string Diciembre = "desde=2026-12-01&hasta=2026-12-31";

    private static async Task CrearTransaccion(HttpClient http, string nombre, decimal monto, string tipo, string categoria, int dia = 1)
    {
        var respuesta = await http.PostAsJsonAsync("/api/Transacciones", new { nombre, monto, tipo, fecha = $"2026-12-{dia:00}", categoria });
        Assert.True(respuesta.IsSuccessStatusCode, await respuesta.Content.ReadAsStringAsync());
    }

    private static async Task<XLWorkbook> Excel(HttpResponseMessage respuesta)
    {
        Assert.True(respuesta.IsSuccessStatusCode, await respuesta.Content.ReadAsStringAsync());
        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", respuesta.Content.Headers.ContentType?.MediaType);
        return new XLWorkbook(new MemoryStream(await respuesta.Content.ReadAsByteArrayAsync()));
    }

    private static bool Contiene(XLWorkbook libro, string texto) =>
        libro.Worksheets.SelectMany(h => h.CellsUsed()).Any(c => c.GetString().Contains(texto));

    [Fact]
    public async Task LasTransaccionesSalenEnExcelConTiposYFormulasYEnPdfDeVariasPaginas()
    {
        var sesion = await fabrica.SesionNuevaAsync();
        await CrearTransaccion(sesion.Http, "Salario", 3_000_000, "ingreso", "Salario");
        for (var i = 0; i < 44; i++) await CrearTransaccion(sesion.Http, $"Compra {i}", 10_000, "gasto", "Alimentación", 1 + i % 28);

        var respuesta = await sesion.Http.GetAsync($"/api/Reportes/transacciones?formato=xlsx&{Diciembre}");
        using var libro = await Excel(respuesta);
        Assert.Equal("HoneyBalance-transacciones-2026-12.xlsx", respuesta.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
        Assert.Equal(new[] { "Resumen", "Transacciones", "Por categoría" }, libro.Worksheets.Select(h => h.Name));

        var hoja = libro.Worksheet("Transacciones");
        var tabla = Assert.Single(hoja.Tables);
        Assert.Equal(45, tabla.DataRange.RowCount());
        Assert.Equal(1, hoja.SheetView.SplitRow);
        Assert.Equal(XLDataType.DateTime, hoja.Cell(2, 1).DataType);
        Assert.Equal(XLDataType.Text, hoja.Cell(2, 2).DataType);
        Assert.Equal(XLDataType.Number, tabla.DataRange.Column(5).CellsUsed().First().DataType);

        var totalGastos = tabla.TotalsRow().Cell(5);
        Assert.Contains("SUBTOTAL", totalGastos.FormulaA1);
        Assert.Equal(440_000d, totalGastos.Value.GetNumber());

        var balance = libro.Worksheet("Resumen").CellsUsed().Single(c => c.GetString() == "Balance").CellRight();
        Assert.Equal(2_560_000d, balance.Value.GetNumber());

        var pdf = await sesion.Http.GetAsync($"/api/Reportes/transacciones?formato=pdf&{Diciembre}");
        Assert.Equal("application/pdf", pdf.Content.Headers.ContentType?.MediaType);
        var bytes = await pdf.Content.ReadAsByteArrayAsync();
        Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
        Assert.True(Regex.Matches(Encoding.Latin1.GetString(bytes), @"/Type\s*/Page\b").Count > 1, "el PDF debería tener más de una página");
    }

    [Fact]
    public async Task UnReporteSoloTraeLosDatosDeQuienLoPide()
    {
        var ana = await fabrica.SesionNuevaAsync();
        var luis = await fabrica.SesionNuevaAsync();
        await CrearTransaccion(ana.Http, "SoloDeAna", 123_456, "gasto", "Privado");
        await CrearTransaccion(luis.Http, "SoloDeLuis", 50_000, "gasto", "Otro");
        var entorno = await ana.Http.PostAsJsonAsync("/api/EntornosPersonales", new
        {
            moduloClave = "deudas",
            titulo = "Plan de Ana",
            datosJson = JsonSerializer.Serialize(new { deudas = new[] { new { nombre = "Tarjeta", saldo = 900_000, pagoMinimo = 50_000 } }, pagoExtra = 100_000 }),
        });
        Assert.True(entorno.IsSuccessStatusCode, await entorno.Content.ReadAsStringAsync());
        var entornoId = (await entorno.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("entornoId").GetInt32();

        foreach (var tipo in new[] { "transacciones", "resumen-mensual", "metas", "empresa", "datos" })
        {
            using var libro = await Excel(await luis.Http.GetAsync($"/api/Reportes/{tipo}?formato=xlsx&{Diciembre}"));
            Assert.False(Contiene(libro, "SoloDeAna"), tipo);
            Assert.False(Contiene(libro, "Plan de Ana"), tipo);
        }
        using (var datos = await Excel(await luis.Http.GetAsync("/api/Reportes/datos?formato=xlsx")))
            Assert.True(Contiene(datos, "SoloDeLuis"));

        Assert.Equal(HttpStatusCode.NotFound, (await luis.Http.GetAsync($"/api/Reportes/entorno?formato=xlsx&id={entornoId}")).StatusCode);
        using var propio = await Excel(await ana.Http.GetAsync($"/api/Reportes/entorno?formato=xlsx&id={entornoId}"));
        Assert.True(Contiene(propio, "Tarjeta"));

        Assert.Equal(HttpStatusCode.Unauthorized, (await fabrica.CreateClient().GetAsync("/api/Reportes/transacciones")).StatusCode);
    }

    [Fact]
    public async Task UnaCalculadoraSeExportaConLosDatosQueEnviaElNavegador()
    {
        var sesion = await fabrica.SesionNuevaAsync();
        var datos = new
        {
            inp = new { tipo = "frances", capital = 1_000_000, plazo = 2, tasa = 2, tipoTasa = "mensual_vencida" },
            resultado = new
            {
                cuota = 515_050,
                interesTotal = 30_100,
                montoTotal = 1_030_100,
                tabla = new[]
                {
                    new { mes = 1, cuota = 515_050, capital = 495_050, interes = 20_000, saldo = 504_950 },
                    new { mes = 2, cuota = 515_050, capital = 504_950, interes = 10_100, saldo = 0 },
                },
            },
        };

        using var libro = await Excel(await sesion.Http.PostAsJsonAsync("/api/Reportes/entorno/emp-credito?formato=xlsx", datos));
        var tabla = Assert.Single(libro.Worksheet("Tabla de amortización").Tables);
        Assert.Equal(2, tabla.DataRange.RowCount());
        Assert.Equal(1_030_100d, tabla.TotalsRow().Cell(2).Value.GetNumber());

        var pdf = await sesion.Http.PostAsJsonAsync("/api/Reportes/entorno/emp-credito?formato=pdf", datos);
        Assert.Equal("application/pdf", pdf.Content.Headers.ContentType?.MediaType);

        Assert.Equal(HttpStatusCode.NotFound, (await sesion.Http.PostAsJsonAsync("/api/Reportes/entorno/no-existe", datos)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await sesion.Http.PostAsJsonAsync("/api/Reportes/entorno/emp-credito?formato=docx", datos)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await sesion.Http.GetAsync("/api/Reportes/no-existe")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await sesion.Http.GetAsync("/api/Reportes/transacciones?desde=2026-12-31&hasta=2026-01-01")).StatusCode);

        // Datos con otra forma no rompen el reporte: sale vacío.
        var raro = await sesion.Http.PostAsJsonAsync("/api/Reportes/entorno/presupuesto?formato=pdf", new { necesidades = "texto", ingresoTotal = "abc" });
        Assert.True(raro.IsSuccessStatusCode, await raro.Content.ReadAsStringAsync());
    }
}
