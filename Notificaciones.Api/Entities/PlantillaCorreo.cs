using System;

namespace Notificaciones.Api.Entities;

public class PlantillaCorreo
{
    public int Id { get; set; }
    public string Codigo { get; set; } = string.Empty; // BIENVENIDA, RECUPERACION_PASSWORD, AVISO_PERFIL
    public string Asunto { get; set; } = string.Empty;
    public string CuerpoHtml { get; set; } = string.Empty;
    public bool Activa { get; set; } = true;
    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;
}
