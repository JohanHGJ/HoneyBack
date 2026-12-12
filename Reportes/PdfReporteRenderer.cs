using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace HoneyBack.Reportes;

public class PdfReporteRenderer : IReporteRenderer
{
    private const string Tinta = "#1F2937";
    private const string Gris = "#6B7280";
    private const string Borde = "#E5E7EB";
    private const string FilaAlterna = "#F9FAFB";
    private const string Dorado = "#EBA94E";

    private static readonly Image Logo;

    static PdfReporteRenderer()
    {
        QuestPDF.Settings.License = LicenseType.Community;
        using var recurso = typeof(PdfReporteRenderer).Assembly.GetManifestResourceStream("HoneyBack.Reportes.logo.png")!;
        using var memoria = new MemoryStream();
        recurso.CopyTo(memoria);
        Logo = Image.FromBinaryData(memoria.ToArray());
    }

    public string Formato => "pdf";
    public string ContentType => "application/pdf";

    public byte[] Renderizar(ReporteDocumento d) => Componer(d).GeneratePdf();

    private static Document Componer(ReporteDocumento d)
    {
        var apaisado = d.Secciones.Any(s => s.Columnas.Count > 6);
        return Document.Create(documento => documento.Page(pagina =>
        {
            pagina.Size(apaisado ? PageSizes.A4.Landscape() : PageSizes.A4);
            pagina.Margin(36);
            pagina.PageColor(Colors.White);
            pagina.DefaultTextStyle(t => t.FontSize(9).FontColor(Tinta));
            pagina.Header().Element(c => Encabezado(c, d));
            pagina.Content().PaddingVertical(14).Column(columna =>
            {
                columna.Spacing(14);
                columna.Item().Element(c => Portada(c, d));
                if (d.Evolucion.Count > 1) columna.Item().Element(c => Grafica(c, d));
                foreach (var seccion in d.Secciones) columna.Item().Element(c => Seccion(c, seccion, seccion.Moneda ?? d.Moneda));
                if (d.Nota is not null) columna.Item().Text(d.Nota).FontSize(8).FontColor(Gris);
            });
            pagina.Footer().Element(c => Pie(c, d));
        }))
        .WithMetadata(new DocumentMetadata { Title = d.Titulo, Author = "HoneyBalance", Creator = "HoneyBalance", CreationDate = d.Generado });
    }

    private static void Encabezado(IContainer contenedor, ReporteDocumento d) =>
        contenedor.BorderBottom(1).BorderColor(Dorado).PaddingBottom(8).Row(fila =>
        {
            fila.ConstantItem(20).AlignMiddle().Image(Logo);
            fila.ConstantItem(8);
            fila.RelativeItem().AlignMiddle().Text(t =>
            {
                t.Span("HoneyBalance").SemiBold();
                t.Span("  " + d.Titulo).FontColor(Gris);
            });
            fila.RelativeItem().AlignMiddle().AlignRight().Text(d.Periodo ?? "").FontColor(Gris);
        });

    private static void Pie(IContainer contenedor, ReporteDocumento d) =>
        contenedor.BorderTop(1).BorderColor(Borde).PaddingTop(6).DefaultTextStyle(t => t.FontSize(8).FontColor(Gris)).Row(fila =>
        {
            fila.RelativeItem().Text($"Generado el {d.Generado.ToString("dd/MM/yyyy HH:mm", ReporteFormato.Cultura)}");
            fila.RelativeItem().AlignRight().Text(t =>
            {
                t.Span("Página ");
                t.CurrentPageNumber();
                t.Span(" de ");
                t.TotalPages();
            });
        });

    private static void Portada(IContainer contenedor, ReporteDocumento d) =>
        contenedor.Column(columna =>
        {
            columna.Item().Text(d.Titulo).FontSize(18).SemiBold();
            if (d.Subtitulo is not null) columna.Item().PaddingTop(2).Text(d.Subtitulo).FontColor(Gris);
            columna.Item().PaddingTop(4).Text(string.Join("  ·  ", new[] { d.Usuario, d.Periodo }.Where(x => !string.IsNullOrWhiteSpace(x)))).FontColor(Gris);

            if (d.Indicadores.Count == 0) return;
            columna.Item().PaddingTop(12).Table(tabla =>
            {
                var porFila = Math.Min(4, d.Indicadores.Count);
                tabla.ColumnsDefinition(c => { for (var i = 0; i < porFila; i++) c.RelativeColumn(); });
                foreach (var indicador in d.Indicadores)
                {
                    tabla.Cell().Padding(3).Border(0.75f).BorderColor(Borde).Padding(9).Column(celda =>
                    {
                        celda.Item().Text(indicador.Etiqueta).FontSize(7.5f).FontColor(Gris);
                        celda.Item().PaddingTop(2).Text(ReporteFormato.Texto(indicador.Valor, indicador.Tipo, d.Moneda)).FontSize(12).SemiBold();
                    });
                }
            });
        });

    private static void Grafica(IContainer contenedor, ReporteDocumento d)
    {
        const float alto = 110;
        var puntos = d.Evolucion.TakeLast(24).ToList();
        var maximo = Math.Max(1, puntos.Max(p => Math.Max(p.Ingresos, p.Gastos)));
        float Altura(decimal valor) => Math.Max(0.5f, (float)(Math.Max(0, valor) / maximo) * alto);

        contenedor.ShowEntire().Column(columna =>
        {
            columna.Item().Row(fila =>
            {
                fila.RelativeItem().Text("Evolución mensual").FontSize(11).SemiBold();
                fila.AutoItem().AlignMiddle().Width(8).Height(8).Background(Tinta);
                fila.AutoItem().PaddingLeft(4).PaddingRight(12).Text("Ingresos").FontSize(8).FontColor(Gris);
                fila.AutoItem().AlignMiddle().Width(8).Height(8).Background(Dorado);
                fila.AutoItem().PaddingLeft(4).Text("Gastos").FontSize(8).FontColor(Gris);
            });
            columna.Item().PaddingTop(8).Height(alto).BorderBottom(1).BorderColor(Borde).Row(fila =>
            {
                foreach (var punto in puntos)
                {
                    fila.RelativeItem().PaddingHorizontal(3).AlignBottom().Row(barras =>
                    {
                        barras.RelativeItem().AlignBottom().Height(Altura(punto.Ingresos)).Background(Tinta);
                        barras.ConstantItem(1.5f);
                        barras.RelativeItem().AlignBottom().Height(Altura(punto.Gastos)).Background(Dorado);
                    });
                }
            });
            columna.Item().PaddingTop(3).Row(fila =>
            {
                foreach (var punto in puntos)
                    fila.RelativeItem().AlignCenter().Text(punto.Etiqueta).FontSize(6.5f).FontColor(Gris);
            });
        });
    }

    private static void Seccion(IContainer contenedor, ReporteSeccion seccion, string moneda)
    {
        var filas = seccion.Filas;
        contenedor.Column(columna =>
        {
            columna.Item().PaddingBottom(6).Text(seccion.Titulo).FontSize(11).SemiBold();
            if (filas.Count == 0)
            {
                columna.Item().Text("Sin registros en este periodo.").FontColor(Gris);
                return;
            }

            columna.Item().Table(tabla =>
            {
                tabla.ColumnsDefinition(c =>
                {
                    foreach (var col in seccion.Columnas) c.RelativeColumn(col.Tipo == TipoDato.Texto ? 3 : col.Tipo == TipoDato.Moneda ? 2.2f : 1.6f);
                });

                tabla.Header(encabezado =>
                {
                    foreach (var col in seccion.Columnas)
                        Alinear(encabezado.Cell().Background("#F3F4F6").BorderBottom(1).BorderColor(Dorado).PaddingVertical(5).PaddingHorizontal(5), col)
                            .Text(col.Titulo).FontSize(8).SemiBold();
                });

                for (var i = 0; i < filas.Count; i++)
                {
                    var fondo = i % 2 == 1 ? FilaAlterna : "#FFFFFF";
                    for (var c = 0; c < seccion.Columnas.Count; c++)
                    {
                        var col = seccion.Columnas[c];
                        Alinear(tabla.Cell().Background(fondo).PaddingVertical(3.5f).PaddingHorizontal(5), col)
                            .Text(ReporteFormato.Texto(filas[i].ElementAtOrDefault(c), col.Tipo, moneda));
                    }
                }

                if (!seccion.Columnas.Any(c => c.Sumar)) return;
                for (var c = 0; c < seccion.Columnas.Count; c++)
                {
                    var col = seccion.Columnas[c];
                    var texto = col.Sumar
                        ? ReporteFormato.Texto(filas.Sum(f => ReporteFormato.Numero(f.ElementAtOrDefault(c)) ?? 0), col.Tipo, moneda)
                        : c == 0 ? "Total" : "";
                    Alinear(tabla.Cell().BorderTop(1).BorderColor(Tinta).PaddingVertical(5).PaddingHorizontal(5), col).Text(texto).Bold();
                }
            });
        });
    }

    private static IContainer Alinear(IContainer celda, ReporteColumna columna) =>
        columna.Tipo is TipoDato.Moneda or TipoDato.Porcentaje or TipoDato.Numero ? celda.AlignRight() : celda;
}
