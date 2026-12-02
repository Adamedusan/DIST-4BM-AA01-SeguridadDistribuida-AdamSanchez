using System.Net.Http.Json;
using Auth.Api.DTOs;
using Auth.Api.Services.Exceptions;
using Microsoft.Extensions.Logging;

namespace Auth.Api.Services;

public interface INotificacionesClient
{
    Task<bool> EnviarNotificacionAsync(SendEmailRequestDto dto, CancellationToken cancellationToken = default);
}

public class NotificacionesClient : INotificacionesClient
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<NotificacionesClient> _logger;

    public NotificacionesClient(HttpClient httpClient, ILogger<NotificacionesClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task<bool> EnviarNotificacionAsync(SendEmailRequestDto dto, CancellationToken cancellationToken = default)
    {
        try
        {
            // NOTA DE SEGURIDAD: Nunca loguear contraseñas, tokens ni enlaces de recuperación
            _logger.LogInformation("Solicitando envío de correo a Notificaciones.Api: Tipo={Tipo}, Destinatario={Destinatario}", 
                dto.TipoNotificacion, dto.Destinatario);

            var response = await _httpClient.PostAsJsonAsync("/api/notificaciones/enviar", dto, cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                _logger.LogInformation("Notificaciones.Api procesó el envío de correo exitosamente para {Destinatario}.", dto.Destinatario);
                return true;
            }

            _logger.LogWarning("Notificaciones.Api respondió con StatusCode no exitoso: {StatusCode}", response.StatusCode);
            return false;
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(ex, "Timeout en llamada a Notificaciones.Api para el destinatario {Destinatario}.", dto.Destinatario);
            return false;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Error de conexión HTTP hacia Notificaciones.Api.");
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Excepción no controlada al comunicarse con Notificaciones.Api.");
            return false;
        }
    }
}
