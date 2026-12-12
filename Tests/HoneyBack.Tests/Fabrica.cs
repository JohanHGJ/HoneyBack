using System.Net.Http.Headers;
using HoneyBack.Models;
using HoneyBack.Servicios;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

// Cada clase levanta su propia API y esta aplica las migraciones al arrancar: en paralelo chocarían sobre una base vacía.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace HoneyBack.Tests;

public record Sesion(HttpClient Http, int UsuarioId);

/// <summary>
/// Levanta la API contra la base indicada en HONEY_TEST_DB: una rama de prueba de Neon o un PostgreSQL local, nunca producción.
/// Los usuarios que crean las pruebas se eliminan al terminar.
/// </summary>
public class Fabrica : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly List<int> _usuarios = new();

    static Fabrica()
    {
        var conexion = Environment.GetEnvironmentVariable("HONEY_TEST_DB");
        if (string.IsNullOrWhiteSpace(conexion))
            throw new InvalidOperationException("Defina HONEY_TEST_DB con la cadena de conexión de una base de prueba (rama de Neon o PostgreSQL local).");

        // Program.cs lee la configuración antes de que WebApplicationFactory pueda sustituirla.
        Environment.SetEnvironmentVariable("ConnectionStrings__conexion", conexion);
        Environment.SetEnvironmentVariable("Jwt__Key", Convert.ToHexString(Guid.NewGuid().ToByteArray()) + Convert.ToHexString(Guid.NewGuid().ToByteArray()));
    }

    public async Task<Sesion> SesionNuevaAsync()
    {
        using var ambito = Services.CreateScope();
        var contexto = ambito.ServiceProvider.GetRequiredService<HoneyBalanceDbContext>();
        var usuario = new Usuario
        {
            NombreCompleto = "Usuario de prueba",
            Email = $"prueba-{Guid.NewGuid():N}@pruebas.invalid",
            PasswordHash = "sin-acceso",
            FechaRegistro = DateTime.SpecifyKind(DateTime.UtcNow, DateTimeKind.Unspecified),
            Activo = true,
        };
        contexto.Usuarios.Add(usuario);
        await contexto.SaveChangesAsync();
        lock (_usuarios) _usuarios.Add(usuario.UsuarioId);

        var (token, _) = ambito.ServiceProvider.GetRequiredService<IJwtTokenService>().Generate(usuario);
        var http = CreateClient();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return new Sesion(http, usuario.UsuarioId);
    }

    public Task InitializeAsync() => Task.CompletedTask;

    async Task IAsyncLifetime.DisposeAsync()
    {
        using var ambito = Services.CreateScope();
        var usuarios = ambito.ServiceProvider.GetRequiredService<IUsuariosService>();
        foreach (var id in _usuarios)
            await usuarios.EliminarCuentaAsync(id);
    }
}
