using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Notificaciones.Api.Data;
using Notificaciones.Api.DTOs;
using Notificaciones.Api.Services;

namespace Notificaciones.Api.Controllers;

[ApiController]
[Route("api/notificaciones")]
public class NotificacionesController : ControllerBase
{
    private readonly INotificacionService _notificacionService;
    private readonly NotificacionesDbContext _dbContext;
    private readonly ILogger<NotificacionesController> _logger;

    public NotificacionesController(
        INotificacionService notificacionService,
        NotificacionesDbContext dbContext,
        ILogger<NotificacionesController> logger)
    {
        _notificacionService = notificacionService;
        _dbContext = dbContext;
        _logger = logger;
    }

    /// <summary>
    /// Envío real de correo electrónico y registro en EnviosCorreo.
    /// Protegido internamente mediante el encabezado 'X-Internal-Api-Key'.
    /// </summary>
    [HttpPost("enviar")]
    public async Task<IActionResult> EnviarNotificacion([FromBody] EnviarNotificacionDto dto)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        try
        {
            var resultado = await _notificacionService.ProcesarYEnviarNotificacionAsync(dto);
            if (!resultado.Exitoso)
            {
                return StatusCode(StatusCodes.Status502BadGateway, resultado);
            }

            return Ok(resultado);
        }
        catch (KeyNotFoundException ex)
        {
            _logger.LogWarning("Plantilla no encontrada: {Message}", ex.Message);
            return NotFound(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error general en el envío de notificación.");
            return StatusCode(StatusCodes.Status500InternalServerError, new
            {
                error = "Ocurrió un error interno al despachar la notificación por correo."
            });
        }
    }

    /// <summary>
    /// Consulta de auditoría de envíos de correo por destinatario.
    /// Excluye estrictamente tokens, contraseñas o datos sensibles.
    /// </summary>
    [HttpGet("historial/{destinatario}")]
    public async Task<IActionResult> ConsultarHistorial(string destinatario)
    {
        var envios = await _dbContext.EnviosCorreo
            .AsNoTracking()
            .Where(e => e.Destinatario == destinatario)
            .OrderByDescending(e => e.FechaIntento)
            .Select(e => new
            {
                e.Id,
                e.UsuarioId,
                e.Destinatario,
                e.TipoNotificacion,
                e.Asunto,
                e.EstadoEnvio,
                e.Proveedor,
                e.FechaIntento,
                e.FechaEnvio
            })
            .ToListAsync();

        return Ok(envios);
    }
}
