using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using HoneyBack.Models;
using HoneyBack.Servicios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace HoneyBack.Tests;

public class SeguridadTests(Fabrica fabrica) : IClassFixture<Fabrica>
{
    private static object Transaccion() =>
        new { nombre = "Compra de prueba", monto = 1000, tipo = "gasto", fecha = "2026-12-01", categoria = "Otros" };

    [Fact]
    public async Task ElRegistroSinRecaptchaSeRechaza()
    {
        var respuesta = await fabrica.CreateClient().PostAsJsonAsync("/api/Auth/register", new
        {
            nombreCompleto = "Sin Captcha",
            email = $"sin-captcha-{Guid.NewGuid():N}@pruebas.invalid",
            password = "Segura#12345",
        });

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Fact]
    public async Task NoSePuedenCrearUsuariosFueraDelRegistro()
    {
        var http = (await fabrica.SesionNuevaAsync()).Http;

        var respuesta = await http.PostAsJsonAsync("/api/Usuarios", new { nombreCompleto = "Intruso", email = "intruso@pruebas.invalid" });

        Assert.Equal(HttpStatusCode.MethodNotAllowed, respuesta.StatusCode);
    }

    [Fact]
    public async Task UnUsuarioNoAccedeALasTransaccionesDeOtro()
    {
        var ana = await fabrica.SesionNuevaAsync();
        var beto = await fabrica.SesionNuevaAsync();
        var creada = await ana.Http.PostAsJsonAsync("/api/Transacciones", Transaccion());
        Assert.Equal(HttpStatusCode.Created, creada.StatusCode);
        var id = (await creada.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("transaccionId").GetInt32();

        Assert.Equal(HttpStatusCode.Forbidden, (await beto.Http.GetAsync($"/api/Transacciones/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await beto.Http.DeleteAsync($"/api/Transacciones/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await beto.Http.GetAsync($"/api/Transacciones/usuario/{ana.UsuarioId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await beto.Http.GetAsync($"/api/MetasAhorro/usuario/{ana.UsuarioId}")).StatusCode);
        Assert.Equal(0, (await beto.Http.GetFromJsonAsync<JsonElement>("/api/Transacciones")).GetArrayLength());
        Assert.Equal(HttpStatusCode.OK, (await ana.Http.GetAsync($"/api/Transacciones/{id}")).StatusCode);
    }

    [Fact]
    public async Task UnMensajeAnonimoNoLoLeeOtroUsuario()
    {
        var usuario = (await fabrica.SesionNuevaAsync()).Http;
        using var ambito = fabrica.Services.CreateScope();
        var contexto = ambito.ServiceProvider.GetRequiredService<HoneyBalanceDbContext>();
        var mensaje = new MensajesContacto
        {
            Nombre = "Visitante",
            Email = "visitante@pruebas.invalid",
            Mensaje = "Mensaje de prueba sin cuenta",
            FechaEnvio = DateTime.SpecifyKind(DateTime.UtcNow, DateTimeKind.Unspecified),
        };
        contexto.MensajesContactos.Add(mensaje);
        await contexto.SaveChangesAsync();

        try
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await fabrica.CreateClient().GetAsync("/api/MensajesContacto")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await usuario.GetAsync($"/api/MensajesContacto/{mensaje.ContactoId}")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await usuario.DeleteAsync($"/api/MensajesContacto/{mensaje.ContactoId}")).StatusCode);
            Assert.Equal(0, (await usuario.GetFromJsonAsync<JsonElement>("/api/MensajesContacto")).GetArrayLength());
        }
        finally
        {
            contexto.MensajesContactos.Remove(mensaje);
            await contexto.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task EliminarLaCuentaNoDejaDatosDelUsuario()
    {
        var sesion = await fabrica.SesionNuevaAsync();
        Assert.Equal(HttpStatusCode.Created, (await sesion.Http.PostAsJsonAsync("/api/Transacciones", Transaccion())).StatusCode);

        using var ambito = fabrica.Services.CreateScope();
        Assert.True(await ambito.ServiceProvider.GetRequiredService<IUsuariosService>().EliminarCuentaAsync(sesion.UsuarioId));

        var contexto = ambito.ServiceProvider.GetRequiredService<HoneyBalanceDbContext>();
        var id = sesion.UsuarioId;
        Assert.False(await contexto.Usuarios.AnyAsync(u => u.UsuarioId == id));
        Assert.False(await contexto.Transacciones.AnyAsync(t => t.UsuarioId == id));
        Assert.False(await contexto.MetasAhorros.AnyAsync(m => m.UsuarioId == id));
        Assert.False(await contexto.EntornosPersonales.AnyAsync(e => e.UsuarioId == id));
        Assert.False(await contexto.ConfiguracionesUsuarios.AnyAsync(c => c.UsuarioId == id));
        Assert.False(await contexto.Sesiones.AnyAsync(s => s.UsuarioId == id));
        Assert.False(await contexto.RefreshTokens.AnyAsync(r => r.UsuarioId == id));
        Assert.False(await contexto.RegistrosLogin.AnyAsync(r => r.UsuarioId == id));
    }
}

/// <summary>Clase aparte: cada clase levanta su propia API y así los contadores de límites empiezan en cero.</summary>
public class LimitesTests(Fabrica fabrica) : IClassFixture<Fabrica>
{
    [Fact]
    public async Task ElSextoIntentoDeLoginEnCincoMinutosSeBloquea()
    {
        var http = fabrica.CreateClient();
        var credenciales = new { email = "nadie@pruebas.invalid", password = "Incorrecta#123" };

        for (var intento = 1; intento <= 5; intento++)
            Assert.NotEqual(HttpStatusCode.TooManyRequests, (await http.PostAsJsonAsync("/api/Auth/login", credenciales)).StatusCode);

        Assert.Equal(HttpStatusCode.TooManyRequests, (await http.PostAsJsonAsync("/api/Auth/login", credenciales)).StatusCode);
    }

    [Fact]
    public async Task LaSolicitud101DelMinutoSeBloquea()
    {
        var http = (await fabrica.SesionNuevaAsync()).Http;

        var respuestas = await Task.WhenAll(Enumerable.Range(0, 101).Select(_ => http.GetAsync("/api/Auth/me")));

        Assert.Equal(1, respuestas.Count(r => r.StatusCode == HttpStatusCode.TooManyRequests));
        Assert.Equal(100, respuestas.Count(r => r.StatusCode == HttpStatusCode.OK));
    }
}
