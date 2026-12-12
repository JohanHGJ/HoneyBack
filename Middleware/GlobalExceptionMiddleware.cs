using System.Net;
using HoneyBack.Servicios;

namespace HoneyBack.Middleware;

public class GlobalExceptionMiddleware(RequestDelegate next, ILogger<GlobalExceptionMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext ctx)
    {
        try
        {
            await next(ctx);
        }
        catch (ReglaNegocioException ex) when (!ctx.Response.HasStarted)
        {
            ctx.Response.StatusCode = (int)HttpStatusCode.BadRequest;
            await ctx.Response.WriteAsJsonAsync(new { mensaje = ex.Message });
        }
        catch (UnauthorizedAccessException) when (!ctx.Response.HasStarted)
        {
            ctx.Response.StatusCode = (int)HttpStatusCode.Unauthorized;
            await ctx.Response.WriteAsJsonAsync(new { mensaje = "Usuario no autenticado" });
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unhandled exception: {Method} {Path}", ctx.Request.Method, ctx.Request.Path);

            if (!ctx.Response.HasStarted)
            {
                ctx.Response.StatusCode = (int)HttpStatusCode.InternalServerError;
                ctx.Response.ContentType = "application/json";
                await ctx.Response.WriteAsJsonAsync(new { mensaje = "MIDDLEWARE_V2_" + ex.GetType().Name + ": " + ex.Message });
            }
        }
    }
}
