using System.Text.Json;
using HoneyBack.Models;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace HoneyBack.Extensions
{
    /// <summary>Avisa en /health cuando la base todavía no tiene todas las migraciones del código desplegado.</summary>
    public class MigracionesHealthCheck(HoneyBalanceDbContext contexto) : IHealthCheck
    {
        public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
        {
            var pendientes = (await contexto.Database.GetPendingMigrationsAsync(cancellationToken)).Count();
            return pendientes == 0
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Degraded($"{pendientes} migraciones pendientes");
        }
    }

    public static class HoneyAppExtensions
    {
        /// <summary>
        /// Aplica las migraciones pendientes al arrancar. Fuera de producción es el comportamiento por
        /// defecto; en producción requiere Database:ApplyMigrationsAtStartup=true.
        /// </summary>
        public static async Task ApplyHoneyMigrationsAsync(this WebApplication app)
        {
            var aplicar = app.Configuration.GetValue<bool?>("Database:ApplyMigrationsAtStartup") ?? !app.Environment.IsProduction();
            if (!aplicar)
            {
                app.Logger.LogInformation("Database:ApplyMigrationsAtStartup=false. Se omiten las migraciones automáticas.");
                return;
            }

            using var ambito = app.Services.CreateScope();
            var logger = ambito.ServiceProvider.GetRequiredService<ILogger<Program>>();

            try
            {
                var contexto = ambito.ServiceProvider.GetRequiredService<HoneyBalanceDbContext>();
                await EsperarBaseDeDatosAsync(contexto, logger);

                var pendientes = (await contexto.Database.GetPendingMigrationsAsync()).Count();
                if (pendientes == 0)
                {
                    logger.LogInformation("La base de datos está actualizada. No hay migraciones pendientes.");
                    return;
                }

                logger.LogInformation("Se encontraron {Count} migraciones pendientes. Aplicando...", pendientes);
                await contexto.Database.MigrateAsync();
                logger.LogInformation("Migraciones aplicadas.");
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error al aplicar migraciones de base de datos.");
                if (!app.Environment.IsDevelopment())
                    throw;
                logger.LogWarning("Se continúa en modo desarrollo a pesar del error de migración.");
            }
        }

        /// <summary>En Docker y en Neon (cómputo suspendido) la base puede tardar en aceptar conexiones.</summary>
        private static async Task EsperarBaseDeDatosAsync(HoneyBalanceDbContext contexto, ILogger logger)
        {
            const int intentos = 15;
            var espera = TimeSpan.FromSeconds(5);

            for (var intento = 1; intento <= intentos; intento++)
            {
                try
                {
                    if (await contexto.Database.CanConnectAsync())
                    {
                        logger.LogInformation("Conexión a la base de datos establecida.");
                        return;
                    }
                }
                catch (Exception ex) when (intento < intentos)
                {
                    logger.LogWarning(ex, "No se pudo conectar a la base de datos. Intento {Attempt}/{MaxRetries}.", intento, intentos);
                }

                await Task.Delay(espera);
            }
        }

        public static void MapHoneyHealthChecks(this WebApplication app)
        {
            app.MapHealthChecks("/health", new HealthCheckOptions
            {
                ResponseWriter = async (context, report) =>
                {
                    context.Response.ContentType = "application/json";
                    await context.Response.WriteAsync(JsonSerializer.Serialize(new
                    {
                        status = report.Status.ToString(),
                        checks = report.Entries.Select(e => new
                        {
                            name = e.Key,
                            status = e.Value.Status.ToString(),
                            description = e.Value.Description,
                            exception = e.Value.Exception?.Message,
                            duration = e.Value.Duration.ToString()
                        })
                    }));
                }
            });
        }
    }
}
