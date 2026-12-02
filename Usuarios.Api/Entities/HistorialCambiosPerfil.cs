using System;

namespace Usuarios.Api.Entities;

public class HistorialCambiosPerfil
{
    public long Id { get; set; }
    public int UsuarioId { get; set; }
    public int ModificadoPorUsuarioId { get; set; }
    public string CampoModificado { get; set; } = string.Empty;
    public string? ValorAnterior { get; set; }
    public string? ValorNuevo { get; set; }
    public DateTime FechaCambio { get; set; } = DateTime.UtcNow;
}
