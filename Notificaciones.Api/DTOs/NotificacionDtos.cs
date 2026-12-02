using System.ComponentModel.DataAnnotations;

namespace Notificaciones.Api.DTOs;

public class EnviarNotificacionDto
{
    public int? UsuarioId { get; set; }

    [Required(ErrorMessage = "El correo destinatario es obligatorio.")]
    [EmailAddress(ErrorMessage = "Formato de correo inválido.")]
    public string Destinatario { get; set; } = string.Empty;

    [Required(ErrorMessage = "El tipo de notificación es obligatorio.")]
    public string TipoNotificacion { get; set; } = string.Empty; // BIENVENIDA, RECUPERACION_PASSWORD

    public Dictionary<string, string> Parametros { get; set; } = new();
}

public class ResultadoEnvioDto
{
    public bool Exitoso { get; set; }
    public string Mensaje { get; set; } = string.Empty;
    public int EnvioId { get; set; }
}
