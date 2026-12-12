using System.Text.RegularExpressions;
using ClosedXML.Excel;

namespace HoneyBack.Reportes;

public class ExcelReporteRenderer : IReporteRenderer
{
    public string Formato => "xlsx";
    public string ContentType => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    public byte[] Renderizar(ReporteDocumento d)
    {
        using var libro = new XLWorkbook();
        libro.Properties.Title = d.Titulo;
        libro.Properties.Author = "HoneyBalance";
        libro.Properties.Created = d.Generado;

        Resumen(libro.AddWorksheet("Resumen"), d);

        var nombres = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Resumen" };
        foreach (var seccion in d.Secciones) Hoja(libro, seccion, seccion.Moneda ?? d.Moneda, nombres);

        using var memoria = new MemoryStream();
        libro.SaveAs(memoria);
        return memoria.ToArray();
    }

    private static void Resumen(IXLWorksheet hoja, ReporteDocumento d)
    {
        hoja.Cell(1, 1).Value = d.Titulo;
        hoja.Cell(1, 1).Style.Font.SetBold().Font.SetFontSize(14);
        var fila = 2;
        if (d.Subtitulo is not null) hoja.Cell(fila++, 1).Value = d.Subtitulo;
        fila++;

        void Dato(string etiqueta, object? valor, TipoDato tipo)
        {
            hoja.Cell(fila, 1).Value = etiqueta;
            Escribir(hoja.Cell(fila, 2), valor, tipo, d.Moneda);
            fila++;
        }

        Dato("Usuario", d.Usuario, TipoDato.Texto);
        if (d.Periodo is not null) Dato("Periodo", d.Periodo, TipoDato.Texto);
        Dato("Generado", d.Generado, TipoDato.Fecha);
        fila++;
        foreach (var indicador in d.Indicadores) Dato(indicador.Etiqueta, indicador.Valor, indicador.Tipo);
        if (d.Nota is not null) hoja.Cell(fila + 1, 1).Value = d.Nota;

        hoja.Column(1).Style.Font.SetFontColor(XLColor.FromHtml("#6B7280"));
        hoja.Cell(1, 1).Style.Font.SetFontColor(XLColor.Black);
        hoja.Column(2).Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Right);
        hoja.Column(1).Width = 32;
        hoja.Column(2).Width = 28;
    }

    private static void Hoja(XLWorkbook libro, ReporteSeccion seccion, string moneda, HashSet<string> nombres)
    {
        var nombre = NombreUnico(seccion.Titulo, nombres);
        var hoja = libro.AddWorksheet(nombre);
        var columnas = seccion.Columnas.Count;

        for (var c = 0; c < columnas; c++) hoja.Cell(1, c + 1).Value = seccion.Columnas[c].Titulo;
        for (var f = 0; f < seccion.Filas.Count; f++)
            for (var c = 0; c < columnas; c++)
                Escribir(hoja.Cell(f + 2, c + 1), seccion.Filas[f].ElementAtOrDefault(c), seccion.Columnas[c].Tipo, moneda);

        // Una tabla de Excel necesita al menos una fila de datos, aunque esté vacía.
        var tabla = hoja.Range(1, 1, Math.Max(2, seccion.Filas.Count + 1), columnas)
            .CreateTable("T_" + Regex.Replace(nombre, @"[^\p{L}\p{Nd}]", "_"));
        tabla.Theme = XLTableTheme.TableStyleLight1;

        if (seccion.Columnas.Any(c => c.Sumar))
        {
            // La fila de totales de la tabla usa SUBTOTAL, así que sigue siendo correcta al filtrar.
            tabla.ShowTotalsRow = true;
            for (var c = 0; c < columnas; c++)
            {
                var campo = tabla.Field(c);
                if (seccion.Columnas[c].Sumar)
                {
                    campo.TotalsRowFunction = XLTotalsRowFunction.Sum;
                    tabla.TotalsRow().Cell(c + 1).Style.NumberFormat.Format = FormatoNumero(seccion.Columnas[c].Tipo, moneda, 0.5m);
                }
                else if (c == 0)
                {
                    campo.TotalsRowLabel = "Total";
                }
            }
            tabla.TotalsRow().Style.Font.SetBold();
        }

        hoja.SheetView.FreezeRows(1);
        hoja.Columns().AdjustToContents(1, Math.Min(seccion.Filas.Count + 2, 500));
        foreach (var columna in hoja.ColumnsUsed())
            columna.Width = Math.Clamp(columna.Width + 2, 10, 60);
    }

    private static void Escribir(IXLCell celda, object? valor, TipoDato tipo, string moneda)
    {
        switch (valor)
        {
            case null:
                return;
            case DateOnly fecha:
                celda.Value = fecha.ToDateTime(TimeOnly.MinValue);
                celda.Style.DateFormat.Format = "dd/mm/yyyy";
                return;
            case DateTime instante:
                celda.Value = instante;
                celda.Style.DateFormat.Format = instante.TimeOfDay == TimeSpan.Zero ? "dd/mm/yyyy" : "dd/mm/yyyy hh:mm";
                return;
        }

        if (ReporteFormato.Numero(valor) is decimal numero)
        {
            celda.Value = numero;
            celda.Style.NumberFormat.Format = FormatoNumero(tipo, moneda, numero);
            return;
        }

        // Asignar un string deja la celda como texto: un valor que empiece por "=" no se evalúa.
        celda.Value = Convert.ToString(valor, ReporteFormato.Cultura);
    }

    private static string FormatoNumero(TipoDato tipo, string moneda, decimal valor) => tipo switch
    {
        TipoDato.Moneda => $"\"{ReporteFormato.Simbolo(moneda)}\" #,##0{(ReporteFormato.Decimales(moneda) == 0 ? "" : ".00")}",
        TipoDato.Porcentaje => "0.0%",
        _ => valor == decimal.Truncate(valor) ? "#,##0" : "#,##0.00",
    };

    private static string NombreUnico(string titulo, HashSet<string> usados)
    {
        var limpio = Regex.Replace(titulo, @"[\[\]:*?/\\']", " ").Trim();
        if (limpio.Length == 0) limpio = "Datos";
        if (limpio.Length > 28) limpio = limpio[..28].TrimEnd();
        var nombre = limpio;
        for (var i = 2; !usados.Add(nombre); i++) nombre = $"{limpio} {i}";
        return nombre;
    }
}
