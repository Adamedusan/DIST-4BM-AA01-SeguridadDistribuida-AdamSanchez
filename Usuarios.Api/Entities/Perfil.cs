using System;

namespace Usuarios.Api.Entities;

public class Perfil
{
    public int Id { get; set; }
    public int UsuarioId { get; set; } // Identificador compartido con AuthDB (sin FK cross-database)
    public string NombreCompleto { get; set; } = string.Empty;
    public string Correo { get; set; } = string.Empty;
    public string? Telefono { get; set; }
    public string? Ciudad { get; set; }
    public string? Direccion { get; set; }
    public bool Activo { get; set; } = true;
    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;
    public DateTime? FechaActualizacion { get; set; }
}
