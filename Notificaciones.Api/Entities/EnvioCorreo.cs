using System;

namespace Notificaciones.Api.Entities;

public class EnvioCorreo
{
    public int Id { get; set; }
    public int? UsuarioId { get; set; } // Referencia lógica sin FK entre BDs
    public string Destinatario { get; set; } = string.Empty;
    public string TipoNotificacion { get; set; } = string.Empty; // BIENVENIDA, RECUPERACION_PASSWORD, AVISO_PERFIL
    public string Asunto { get; set; } = string.Empty;
    public string EstadoEnvio { get; set; } = "Pendiente"; // Enviado, Fallido
    public string Proveedor { get; set; } = "SMTP";
    public string? DetalleError { get; set; } // Solo mensaje técnico genérico, NUNCA tokens ni claves
    public DateTime FechaIntento { get; set; } = DateTime.UtcNow;
    public DateTime? FechaEnvio { get; set; }
}
