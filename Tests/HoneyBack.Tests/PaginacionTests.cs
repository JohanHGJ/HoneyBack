using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using HoneyBack.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace HoneyBack.Tests;

public class PaginacionTests(Fabrica fabrica) : IClassFixture<Fabrica>
{
    private static Task<JsonElement> Json(HttpClient http, string ruta) => http.GetFromJsonAsync<JsonElement>(ruta);

    private static string[] Nombres(JsonElement pagina) =>
        pagina.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("nombre").GetString()!).ToArray();

    private static void EsPagina(JsonElement respuesta, int total, int pagina, int tamano, int items)
    {
        Assert.Equal(total, respuesta.GetProperty("total").GetInt32());
        Assert.Equal(pagina, respuesta.GetProperty("pagina").GetInt32());
        Assert.Equal(tamano, respuesta.GetProperty("tamano").GetInt32());
        Assert.Equal(items, respuesta.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task LasTransaccionesSePaginanSoloSiSePidePagina()
    {
        const string ruta = "/api/Transacciones";
        var http = (await fabrica.SesionNuevaAsync()).Http;
        for (var dia = 1; dia <= 3; dia++)
        {
            var creada = await http.PostAsJsonAsync(ruta, new { nombre = $"Compra {dia}", monto = 1000, tipo = "gasto", fecha = $"2026-12-0{dia}" });
            Assert.Equal(HttpStatusCode.Created, creada.StatusCode);
        }

        var sinPaginar = await Json(http, ruta);
        Assert.Equal(JsonValueKind.Array, sinPaginar.ValueKind);
        Assert.Equal(3, sinPaginar.GetArrayLength());

        var primera = await Json(http, $"{ruta}?pagina=1&tamano=2");
        EsPagina(primera, total: 3, pagina: 1, tamano: 2, items: 2);
        Assert.Equal(new[] { "Compra 3", "Compra 2" }, Nombres(primera));

        var segunda = await Json(http, $"{ruta}?pagina=2&tamano=2");
        EsPagina(segunda, total: 3, pagina: 2, tamano: 2, items: 1);
        Assert.Equal(new[] { "Compra 1" }, Nombres(segunda));

        EsPagina(await Json(http, $"{ruta}?pagina=3&tamano=2"), total: 3, pagina: 3, tamano: 2, items: 0);
        EsPagina(await Json(http, $"{ruta}?pagina=1"), total: 3, pagina: 1, tamano: 20, items: 3);
        EsPagina(await Json(http, $"{ruta}?pagina=1&tamano=500"), total: 3, pagina: 1, tamano: 100, items: 3);
        EsPagina(await Json(http, $"{ruta}?pagina=2147483647&tamano=100"), total: 3, pagina: 2147483647, tamano: 100, items: 0);

        Assert.Equal(JsonValueKind.Array, (await Json(http, $"{ruta}?tamano=2")).ValueKind);
        Assert.Equal(HttpStatusCode.BadRequest, (await http.GetAsync($"{ruta}?pagina=0")).StatusCode);
    }

    [Fact]
    public async Task LasMetasSePaginanSoloSiSePidePagina()
    {
        const string ruta = "/api/MetasAhorro";
        var http = (await fabrica.SesionNuevaAsync()).Http;
        foreach (var nombre in new[] { "Viaje", "Casa" })
            Assert.Equal(HttpStatusCode.Created, (await http.PostAsJsonAsync(ruta, new { nombre, montoObjetivo = 1000 })).StatusCode);

        Assert.Equal(2, (await Json(http, ruta)).GetArrayLength());

        var primera = await Json(http, $"{ruta}?pagina=1&tamano=1");
        var segunda = await Json(http, $"{ruta}?pagina=2&tamano=1");
        EsPagina(primera, total: 2, pagina: 1, tamano: 1, items: 1);
        EsPagina(segunda, total: 2, pagina: 2, tamano: 1, items: 1);
        Assert.Equal(new[] { "Casa", "Viaje" }, Nombres(primera).Concat(Nombres(segunda)).Order().ToArray());
    }

    [Fact]
    public async Task LosMensajesSePaginanSoloSiSePidePagina()
    {
        const string ruta = "/api/MensajesContacto";
        var sesion = await fabrica.SesionNuevaAsync();
        using var ambito = fabrica.Services.CreateScope();
        var contexto = ambito.ServiceProvider.GetRequiredService<HoneyBalanceDbContext>();

        // Se insertan en la base y no por la API para que la prueba no envíe la notificación por correo.
        var ahora = DateTime.SpecifyKind(DateTime.UtcNow, DateTimeKind.Unspecified);
        contexto.MensajesContactos.AddRange(Enumerable.Range(1, 2).Select(n => new MensajesContacto
        {
            Nombre = $"Mensaje {n}",
            Email = "paginacion@pruebas.invalid",
            Mensaje = "Mensaje de prueba de paginación",
            FechaEnvio = ahora.AddMinutes(n),
            UsuarioId = sesion.UsuarioId,
        }));
        await contexto.SaveChangesAsync();

        try
        {
            Assert.Equal(2, (await Json(sesion.Http, ruta)).GetArrayLength());

            var primera = await Json(sesion.Http, $"{ruta}?pagina=1&tamano=1");
            EsPagina(primera, total: 2, pagina: 1, tamano: 1, items: 1);
            Assert.Equal(new[] { "Mensaje 2" }, Nombres(primera));
            Assert.Equal(new[] { "Mensaje 1" }, Nombres(await Json(sesion.Http, $"{ruta}?pagina=2&tamano=1")));
        }
        finally
        {
            await contexto.MensajesContactos.Where(m => m.UsuarioId == sesion.UsuarioId).ExecuteDeleteAsync();
        }
    }
}
