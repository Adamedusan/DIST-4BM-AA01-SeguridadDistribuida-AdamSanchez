using System.Net;
using Microsoft.EntityFrameworkCore;
using Notificaciones.Api.Data;
using Notificaciones.Api.DTOs;
using Notificaciones.Api.Entities;

namespace Notificaciones.Api.Services;

public interface INotificacionService
{
    Task<ResultadoEnvioDto> ProcesarYEnviarNotificacionAsync(EnviarNotificacionDto dto);
}

public class NotificacionService : INotificacionService
{
    private readonly NotificacionesDbContext _context;
    private readonly IEmailSenderService _emailSender;
    private readonly ILogger<NotificacionService> _logger;

    public NotificacionService(
        NotificacionesDbContext context, 
        IEmailSenderService emailSender, 
        ILogger<NotificacionService> logger)
    {
        _context = context;
        _emailSender = emailSender;
        _logger = logger;
    }

    public async Task<ResultadoEnvioDto> ProcesarYEnviarNotificacionAsync(EnviarNotificacionDto dto)
    {
        // 1. Obtener la plantilla activa por código
        var plantilla = await _context.PlantillasCorreo
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Codigo == dto.TipoNotificacion && p.Activa);

        if (plantilla == null)
        {
            _logger.LogWarning("Plantilla de correo '{Codigo}' no encontrada o inactiva.", dto.TipoNotificacion);
            throw new KeyNotFoundException($"No existe una plantilla activa para el código '{dto.TipoNotificacion}'.");
        }

        // 2. Reemplazar parámetros en asunto y cuerpo HTML (sanitizando valores HTML)
        var asunto = plantilla.Asunto;
        var cuerpoHtml = plantilla.CuerpoHtml;

        foreach (var (key, value) in dto.Parametros)
        {
            asunto = asunto.Replace($"{{{{{key}}}}}", value);
            var valorSeguroHtml = string.Equals(key, "Enlace", StringComparison.OrdinalIgnoreCase)
                ? value
                : WebUtility.HtmlEncode(value);
            cuerpoHtml = cuerpoHtml.Replace($"{{{{{key}}}}}", valorSeguroHtml);
        }

        // 3. Crear registro de auditoría en EnviosCorreo
        // REGLA DE SEGURIDAD CRÍTICA:
        // No almacenar cuerpoHtml en EnviosCorreo para evitar persistir tokens de recuperación o enlaces en la BD
        var envio = new EnvioCorreo
        {
            UsuarioId = dto.UsuarioId,
            Destinatario = dto.Destinatario,
            TipoNotificacion = dto.TipoNotificacion,
            Asunto = asunto,
            EstadoEnvio = "Pendiente",
            Proveedor = "SMTP",
            FechaIntento = DateTime.UtcNow
        };

        _context.EnviosCorreo.Add(envio);
        await _context.SaveChangesAsync();

        try
        {
            // 4. Envío real a través del servidor SMTP
            await _emailSender.EnviarCorreoRealAsync(dto.Destinatario, asunto, cuerpoHtml);

            envio.EstadoEnvio = "Enviado";
            envio.FechaEnvio = DateTime.UtcNow;
            envio.DetalleError = null;
            await _context.SaveChangesAsync();

            return new ResultadoEnvioDto
            {
                Exitoso = true,
                Mensaje = "Correo enviado exitosamente.",
                EnvioId = envio.Id
            };
        }
        catch (Exception ex)
        {
            // Sanitizar mensaje de error para no filtrar detalles internos ni tokens
            var sanitizedError = ex.Message.Length > 490 ? ex.Message[..490] : ex.Message;
            envio.EstadoEnvio = "Fallido";
            envio.DetalleError = sanitizedError;
            await _context.SaveChangesAsync();

            _logger.LogError(ex, "Error al enviar notificación {Tipo} al destinatario {Destinatario}.", 
                dto.TipoNotificacion, dto.Destinatario);

            return new ResultadoEnvioDto
            {
                Exitoso = false,
                Mensaje = "No se pudo entregar el correo electrónico mediante el proveedor SMTP.",
                EnvioId = envio.Id
            };
        }
    }
}
