using System.Text.Json.Serialization;
using HoneyBack.Data.Seeders;
using HoneyBack.Extensions;
using HoneyBack.Middleware;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles;
        options.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
    });

builder.Services.AddHoneyDatabase(builder.Configuration);
builder.Services.AddHoneyServices();
builder.Services.AddHoneyEmail(builder.Configuration);
builder.Services.AddHoneyCors(builder.Configuration);
builder.Services.AddHoneyAuth(builder.Configuration, builder.Environment);
builder.Services.AddHoneyRateLimiting();
builder.Services.AddHoneySwagger();

var app = builder.Build();

await app.ApplyHoneyMigrationsAsync();

app.UseForwardedHeaders();
app.UseMiddleware<GlobalExceptionMiddleware>();
app.UseMiddleware<SecurityHeadersMiddleware>();

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseCors(HoneyServiciosExtensions.PoliticaCors);

if (builder.Configuration.GetValue<bool?>("Swagger:Enabled") ?? !app.Environment.IsProduction())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "HoneyBack API v1");
        c.RoutePrefix = "swagger";
    });
}

app.MapHoneyHealthChecks();

app.UseAuthentication();
// Después de autenticar para poder particionar por usuario, y antes de autorizar para que
// las solicitudes sin token también cuenten contra el límite por IP.
app.UseRateLimiter();
app.UseAuthorization();

app.MapControllers();

if (args.Contains("--seed"))
{
    using var ambito = app.Services.CreateScope();
    await ambito.ServiceProvider.GetRequiredService<AnalyticsSeedService>().SeedAsync();
    Console.WriteLine("Seed completado.");
    return;
}

app.Run();

// Visible para WebApplicationFactory en las pruebas de integración.
public partial class Program { }
