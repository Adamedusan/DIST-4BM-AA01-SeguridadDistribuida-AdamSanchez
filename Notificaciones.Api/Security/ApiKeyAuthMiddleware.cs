using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace Notificaciones.Api.Security;

public class ApiKeyAuthMiddleware
{
    private readonly RequestDelegate _next;
    private const string ApiKeyHeaderName = "X-Internal-Api-Key";

    public ApiKeyAuthMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, IConfiguration configuration)
    {
        // Permitir preflight CORS y Swagger sin credenciales
        if (HttpMethods.IsOptions(context.Request.Method))
        {
            await _next(context);
            return;
        }

        var path = context.Request.Path.Value?.ToLowerInvariant() ?? string.Empty;
        if (path.StartsWith("/swagger") || path == "/" || path == "/health")
        {
            await _next(context);
            return;
        }

        // 1. Si llega X-Internal-Api-Key (comunicación entre microservicios), validarla en tiempo constante
        if (context.Request.Headers.TryGetValue(ApiKeyHeaderName, out var extractedApiKey))
        {
            var configuredApiKey = configuration["InternalSecurity:ApiKey"];
            if (string.IsNullOrWhiteSpace(configuredApiKey))
            {
                context.Response.StatusCode = (int)HttpStatusCode.InternalServerError;
                await context.Response.WriteAsJsonAsync(new
                {
                    error = "Configuración del servidor incompleta: falta 'InternalSecurity:ApiKey'."
                });
                return;
            }

            var expectedBytes = Encoding.UTF8.GetBytes(configuredApiKey);
            var actualBytes = Encoding.UTF8.GetBytes(extractedApiKey.ToString());

            if (!CryptographicOperations.FixedTimeEquals(expectedBytes, actualBytes))
            {
                context.Response.StatusCode = (int)HttpStatusCode.Forbidden;
                await context.Response.WriteAsJsonAsync(new
                {
                    error = "Acceso interno denegado: API Key no coincide con la credencial autorizada."
                });
                return;
            }

            await _next(context);
            return;
        }

        // 2. Si viene autenticado por JWT Bearer, exigir estrictamente rol Administrador
        if (context.User.Identity?.IsAuthenticated == true)
        {
            if (!context.User.IsInRole("Administrador"))
            {
                context.Response.StatusCode = (int)HttpStatusCode.Forbidden;
                await context.Response.WriteAsJsonAsync(new
                {
                    error = "Acceso denegado: el rol Cliente no tiene permisos para despachar ni auditar notificaciones."
                });
                return;
            }

            await _next(context);
            return;
        }

        // 3. Sin API Key ni JWT válido -> 401 Unauthorized
        context.Response.StatusCode = (int)HttpStatusCode.Unauthorized;
        await context.Response.WriteAsJsonAsync(new
        {
            error = "Acceso no autorizado: se requiere token JWT de Administrador o el encabezado 'X-Internal-Api-Key'."
        });
    }
}
