using System.Text;
using System.Threading.RateLimiting;
using HoneyBack.Data.Seeders;
using HoneyBack.Models;
using HoneyBack.Reportes;
using HoneyBack.Reportes.Proveedores;
using HoneyBack.Servicios;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Npgsql;
using Resend;

namespace HoneyBack.Extensions
{
    public static class HoneyServiciosExtensions
    {
        public const string PoliticaCors = "AllowAngularApp";

        public static IServiceCollection AddHoneyDatabase(this IServiceCollection services, IConfiguration configuration)
        {
            var cadena = configuration.GetConnectionString("conexion");
            if (string.IsNullOrWhiteSpace(cadena))
                throw new InvalidOperationException("ConnectionStrings:conexion no configurado");

            var conexion = NormalizarCadenaNpgsql(cadena);

            services.AddDbContext<HoneyBalanceDbContext>(options =>
                options.UseNpgsql(conexion, npgsql =>
                    npgsql.EnableRetryOnFailure(maxRetryCount: 5, maxRetryDelay: TimeSpan.FromSeconds(10), errorCodesToAdd: null)));

            services.AddHealthChecks()
                .AddNpgSql(conexion, name: "postgresql", timeout: TimeSpan.FromSeconds(30))
                .AddCheck<MigracionesHealthCheck>("migraciones");

            return services;
        }

        public static IServiceCollection AddHoneyServices(this IServiceCollection services)
        {
            services.AddScoped<IAuthService, AuthService>();
            services.AddScoped<IUsuariosService, UsuariosService>();
            services.AddScoped<ISesionesService, SesionesService>();
            services.AddScoped<IMensajesContactoService, MensajesContactoService>();
            services.AddScoped<IMetasAhorroService, MetasAhorroService>();
            services.AddScoped<IConfiguracionesUsuarioService, ConfiguracionesUsuarioService>();
            services.AddScoped<ITransaccionesService, TransaccionesService>();
            services.AddScoped<IEntornosPersonalesService, EntornosPersonalesService>();
            services.AddScoped<IEmpresaService, EmpresaService>();
            services.AddScoped<IReporteProveedor, TransaccionesReporte>();
            services.AddScoped<IReporteProveedor, ResumenMensualReporte>();
            services.AddScoped<IReporteProveedor, MetasReporte>();
            services.AddScoped<IReporteProveedor, EmpresaReporte>();
            services.AddScoped<IReporteProveedor, DatosUsuarioReporte>();
            services.AddScoped<EntornoReporte>();
            services.AddScoped<IReporteProveedor>(sp => sp.GetRequiredService<EntornoReporte>());
            services.AddSingleton<IReporteRenderer, PdfReporteRenderer>();
            services.AddSingleton<IReporteRenderer, ExcelReporteRenderer>();
            services.AddScoped<IOnboardingService, OnboardingService>();
            services.AddScoped<IAdminService, AdminService>();
            services.AddScoped<AnalyticsSeedService>();
            services.AddScoped<IJwtTokenService, JwtTokenService>();
            services.AddHttpClient<IRecaptchaService, RecaptchaService>();
            services.AddScoped<IRecaptchaService, RecaptchaService>();
            return services;
        }

        public static IServiceCollection AddHoneyEmail(this IServiceCollection services, IConfiguration configuration)
        {
            var apiKey = configuration["Resend:ApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                services.AddScoped<IEmailService, NoOpEmailService>();
                Console.WriteLine("[ADVERTENCIA] Resend:ApiKey no configurada. Los correos no se enviarán.");
                return services;
            }

            services.AddOptions();
            services.AddHttpClient<IResend, ResendClient>();
            services.Configure<ResendClientOptions>(options => options.ApiToken = apiKey);
            services.AddScoped<IEmailService, ResendEmailService>();
            return services;
        }

        public static IServiceCollection AddHoneyCors(this IServiceCollection services, IConfiguration configuration)
        {
            var origenes = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>();
            var csv = configuration["Cors:AllowedOriginsCsv"];
            if (!string.IsNullOrWhiteSpace(csv))
                origenes = csv.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (origenes.Length == 0)
                origenes = new[] { "http://localhost:4200", "http://localhost:4201" };

            return services.AddCors(options => options.AddPolicy(PoliticaCors, policy =>
                policy.WithOrigins(origenes)
                    .WithHeaders("Content-Type", "Authorization", "X-Requested-With")
                    .WithExposedHeaders("Content-Disposition")
                    .WithMethods("GET", "POST", "PUT", "DELETE", "PATCH", "OPTIONS")
                    .AllowCredentials()));
        }

        public static IServiceCollection AddHoneyAuth(this IServiceCollection services, IConfiguration configuration, IHostEnvironment entorno)
        {
            var clave = configuration["Jwt:Key"];
            if (string.IsNullOrWhiteSpace(clave))
            {
                if (!entorno.IsDevelopment())
                    throw new InvalidOperationException("Jwt:Key no configurado. Defina la variable de entorno Jwt__Key.");

                clave = "DEV-PLACEHOLDER-CHANGE-ME-123456789012345678901234";
                Console.WriteLine("[ADVERTENCIA] Jwt:Key no configurado. Se usa una clave temporal de desarrollo.");
            }

            services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
                .AddJwtBearer(options =>
                {
                    options.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidateIssuer = true,
                        ValidateAudience = true,
                        ValidateIssuerSigningKey = true,
                        ValidateLifetime = true,
                        ClockSkew = TimeSpan.Zero,
                        ValidIssuer = configuration["Jwt:Issuer"],
                        ValidAudience = configuration["Jwt:Audience"],
                        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(clave))
                    };
                });

            services.AddAuthorization(options =>
            {
                options.AddPolicy("SuperAdmin", policy => policy.RequireRole(RolUsuario.SuperAdmin.ToString()));
                options.AddPolicy("AdminOrSuperAdmin", policy =>
                    policy.RequireRole(RolUsuario.SuperAdmin.ToString(), RolUsuario.Administrador.ToString()));
            });

            return services;
        }

        /// <summary>
        /// 5 intentos cada 5 minutos por IP en autenticación y en contacto; 100 solicitudes por minuto
        /// por usuario (o por IP sin sesión) en el resto.
        /// </summary>
        public static IServiceCollection AddHoneyRateLimiting(this IServiceCollection services)
        {
            services.AddRateLimiter(options =>
            {
                options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
                options.OnRejected = async (ctx, _) =>
                {
                    var origen = ctx.HttpContext.Request.Headers.Origin.ToString();
                    if (!string.IsNullOrEmpty(origen))
                    {
                        ctx.HttpContext.Response.Headers["Access-Control-Allow-Origin"] = origen;
                        ctx.HttpContext.Response.Headers["Access-Control-Allow-Credentials"] = "true";
                    }
                    ctx.HttpContext.Response.ContentType = "application/json";
                    await ctx.HttpContext.Response.WriteAsJsonAsync(
                        new { mensaje = "Demasiadas solicitudes. Intenta de nuevo más tarde." });
                };

                options.AddPolicy("auth", ctx => PorIp(ctx, 5, TimeSpan.FromMinutes(5)));

                // Mismo límite que auth pero en su propia partición, para que enviar mensajes no consuma intentos de login.
                options.AddPolicy("contacto", ctx => PorIp(ctx, 5, TimeSpan.FromMinutes(5)));

                // Generar un archivo cuesta mucho más que una consulta normal.
                options.AddPolicy("reportes", ctx => Ventana($"reportes:{ctx.User.GetUserId()?.ToString() ?? IpCliente(ctx)}", 20, TimeSpan.FromMinutes(1)));

                // Límite general como GlobalLimiter y no como política: RequireRateLimiting sobre MapControllers
                // reemplaza el [EnableRateLimiting("auth")] de las acciones, mientras que el global se suma a él.
                options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx =>
                {
                    if (ctx.Request.Path.StartsWithSegments("/health"))
                        return RateLimitPartition.GetNoLimiter("health");

                    var usuarioId = ctx.User.GetUserId();
                    var clave = usuarioId.HasValue ? $"usuario:{usuarioId.Value}" : $"ip:{IpCliente(ctx)}";
                    return Ventana(clave, 100, TimeSpan.FromMinutes(1));
                });
            });

            // Render termina TLS en su proxy: sin esto RemoteIpAddress es la IP del proxy y todos los clientes
            // compartirían la misma partición de límites. Se toma solo el último salto, el que agrega Render.
            services.Configure<ForwardedHeadersOptions>(options =>
            {
                options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
                options.ForwardLimit = 1;
                options.KnownNetworks.Clear();
                options.KnownProxies.Clear();
            });

            return services;
        }

        public static IServiceCollection AddHoneySwagger(this IServiceCollection services)
        {
            services.AddEndpointsApiExplorer();
            return services.AddSwaggerGen(c =>
            {
                c.SwaggerDoc("v1", new OpenApiInfo
                {
                    Title = "HoneyBack API",
                    Version = "v1",
                    Description = "API de HoneyBack con autenticación JWT"
                });

                c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
                {
                    Name = "Authorization",
                    Type = SecuritySchemeType.Http,
                    Scheme = "bearer",
                    BearerFormat = "JWT",
                    In = ParameterLocation.Header,
                    Description = "Token JWT obtenido en /api/Auth/login."
                });

                c.AddSecurityRequirement(new OpenApiSecurityRequirement
                {
                    {
                        new OpenApiSecurityScheme
                        {
                            Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
                        },
                        Array.Empty<string>()
                    }
                });
            });
        }

        private static string IpCliente(HttpContext ctx) => ctx.Connection.RemoteIpAddress?.ToString() ?? "desconocida";

        private static RateLimitPartition<string> PorIp(HttpContext ctx, int limite, TimeSpan ventana) =>
            Ventana($"ip:{IpCliente(ctx)}", limite, ventana);

        private static RateLimitPartition<string> Ventana(string clave, int limite, TimeSpan ventana) =>
            RateLimitPartition.GetFixedWindowLimiter(clave, _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = limite,
                Window = ventana,
                QueueLimit = 0,
                AutoReplenishment = true
            });

        /// <summary>
        /// Acepta la cadena en formato Npgsql o como URI (postgresql://usuario:clave@host/base?sslmode=require),
        /// que es como la entregan Neon y Render.
        /// </summary>
        private static string NormalizarCadenaNpgsql(string cadena)
        {
            var limpia = cadena.Trim().Trim('"').Trim();

            if (limpia.StartsWith("<", StringComparison.Ordinal) && limpia.EndsWith(">", StringComparison.Ordinal))
                limpia = limpia[1..^1].Trim();

            // El servicio de analíticas usa el prefijo de SQLAlchemy (postgresql+asyncpg://).
            if (limpia.StartsWith("postgresql+", StringComparison.OrdinalIgnoreCase))
            {
                var finEsquema = limpia.IndexOf("://", StringComparison.Ordinal);
                if (finEsquema > 0)
                    limpia = "postgresql" + limpia[finEsquema..];
            }

            var esUri =
                limpia.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase) ||
                limpia.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase);
            if (!esUri)
                return limpia;

            var uri = new Uri(limpia, UriKind.Absolute);
            var credenciales = uri.UserInfo.Split(':', 2);
            var baseDatos = uri.AbsolutePath.Trim('/');

            if (credenciales.Length != 2 || string.IsNullOrWhiteSpace(baseDatos))
                throw new InvalidOperationException("ConnectionStrings:conexion no tiene formato válido para PostgreSQL URI.");

            var constructor = new NpgsqlConnectionStringBuilder
            {
                Host = uri.Host,
                Port = uri.IsDefaultPort ? 5432 : uri.Port,
                Database = baseDatos,
                Username = Uri.UnescapeDataString(credenciales[0]),
                Password = Uri.UnescapeDataString(credenciales[1]),
                SslMode = SslMode.Require
            };

            foreach (var par in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var partes = par.Split('=', 2, StringSplitOptions.TrimEntries);
                var nombre = Uri.UnescapeDataString(partes[0]);
                var valor = partes.Length == 2 ? Uri.UnescapeDataString(partes[1]) : string.Empty;

                if (nombre.Equals("sslmode", StringComparison.OrdinalIgnoreCase) &&
                    Enum.TryParse<SslMode>(valor, ignoreCase: true, out var sslMode))
                {
                    constructor.SslMode = sslMode;
                }
                else if ((nombre.Equals("channel_binding", StringComparison.OrdinalIgnoreCase) ||
                          nombre.Equals("channelbinding", StringComparison.OrdinalIgnoreCase)) &&
                         Enum.TryParse<ChannelBinding>(valor, ignoreCase: true, out var channelBinding))
                {
                    constructor.ChannelBinding = channelBinding;
                }
            }

            return constructor.ConnectionString;
        }
    }
}
