using Microsoft.EntityFrameworkCore;
using Usuarios.Api.Data;
using Usuarios.Api.DTOs;
using Usuarios.Api.Entities;

namespace Usuarios.Api.Services;

public interface IPerfilService
{
    Task<PerfilDto> CrearPerfilAsync(CrearPerfilDto dto);
    Task<PerfilDto?> ObtenerPorUsuarioIdAsync(int usuarioId);
    Task<PerfilDto> ActualizarPerfilAsync(int usuarioId, ActualizarPerfilDto dto, int modificadoPorUsuarioId, bool esAdministrador = false);
    Task<List<HistorialCambioDto>> ObtenerHistorialAsync(int usuarioId);
    Task<List<PerfilDto>> ListarPerfilesAsync();
}

public class PerfilService : IPerfilService
{
    private readonly UsuariosDbContext _context;
    private readonly ILogger<PerfilService> _logger;

    public PerfilService(UsuariosDbContext context, ILogger<PerfilService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<PerfilDto> CrearPerfilAsync(CrearPerfilDto dto)
    {
        var existe = await _context.Perfiles.AnyAsync(p => p.UsuarioId == dto.UsuarioId);
        if (existe)
        {
            throw new InvalidOperationException($"Ya existe un perfil registrado para el UsuarioId '{dto.UsuarioId}'.");
        }

        var perfil = new Perfil
        {
            UsuarioId = dto.UsuarioId,
            NombreCompleto = dto.NombreCompleto.Trim(),
            Correo = dto.Correo.Trim().ToLowerInvariant(),
            Telefono = dto.Telefono?.Trim(),
            Ciudad = dto.Ciudad?.Trim(),
            Direccion = dto.Direccion?.Trim(),
            Activo = true,
            FechaCreacion = DateTime.UtcNow
        };

        _context.Perfiles.Add(perfil);
        await _context.SaveChangesAsync();

        _logger.LogInformation("Perfil creado exitosamente en UsuariosDB (Id={PerfilId}) para UsuarioId={UsuarioId}", perfil.Id, dto.UsuarioId);

        return MapToDto(perfil);
    }

    public async Task<PerfilDto?> ObtenerPorUsuarioIdAsync(int usuarioId)
    {
        var perfil = await _context.Perfiles.AsNoTracking().FirstOrDefaultAsync(p => p.UsuarioId == usuarioId);
        return perfil == null ? null : MapToDto(perfil);
    }

    public async Task<PerfilDto> ActualizarPerfilAsync(int usuarioId, ActualizarPerfilDto dto, int modificadoPorUsuarioId, bool esAdministrador = false)
    {
        var perfil = await _context.Perfiles.FirstOrDefaultAsync(p => p.UsuarioId == usuarioId);
        if (perfil == null)
        {
            throw new KeyNotFoundException($"No se encontró perfil para el usuario con ID '{usuarioId}'.");
        }

        if (!esAdministrador)
        {
            if (!perfil.Activo)
            {
                throw new UnauthorizedAccessException("El perfil comercial está deshabilitado y no puede ser modificado por el cliente.");
            }

            if (dto.Activo != perfil.Activo)
            {
                throw new UnauthorizedAccessException("Solo un Administrador puede cambiar el estado activo de un perfil.");
            }
        }

        var ahora = DateTime.UtcNow;
        var cambios = new List<HistorialCambiosPerfil>();

        void RegistrarCambio(string campo, string? anterior, string? nuevo)
        {
            if (anterior != nuevo)
            {
                cambios.Add(new HistorialCambiosPerfil
                {
                    UsuarioId = usuarioId,
                    ModificadoPorUsuarioId = modificadoPorUsuarioId,
                    CampoModificado = campo,
                    ValorAnterior = anterior,
                    ValorNuevo = nuevo,
                    FechaCambio = ahora
                });
            }
        }

        RegistrarCambio(nameof(Perfil.NombreCompleto), perfil.NombreCompleto, dto.NombreCompleto.Trim());
        perfil.NombreCompleto = dto.NombreCompleto.Trim();

        RegistrarCambio(nameof(Perfil.Telefono), perfil.Telefono, dto.Telefono?.Trim());
        perfil.Telefono = dto.Telefono?.Trim();

        RegistrarCambio(nameof(Perfil.Ciudad), perfil.Ciudad, dto.Ciudad?.Trim());
        perfil.Ciudad = dto.Ciudad?.Trim();

        RegistrarCambio(nameof(Perfil.Direccion), perfil.Direccion, dto.Direccion?.Trim());
        perfil.Direccion = dto.Direccion?.Trim();

        if (esAdministrador)
        {
            RegistrarCambio(nameof(Perfil.Activo), perfil.Activo.ToString(), dto.Activo.ToString());
            perfil.Activo = dto.Activo;
        }

        if (cambios.Count > 0)
        {
            perfil.FechaActualizacion = ahora;
            _context.HistorialCambiosPerfil.AddRange(cambios);
            _logger.LogInformation("Se auditaron {Count} cambios para el perfil {UsuarioId} por el usuario {ModificadoPor}.",
                cambios.Count, usuarioId, modificadoPorUsuarioId);
        }

        await _context.SaveChangesAsync();
        return MapToDto(perfil);
    }

    public async Task<List<HistorialCambioDto>> ObtenerHistorialAsync(int usuarioId)
    {
        return await _context.HistorialCambiosPerfil
            .AsNoTracking()
            .Where(h => h.UsuarioId == usuarioId)
            .OrderByDescending(h => h.FechaCambio)
            .Select(h => new HistorialCambioDto
            {
                Id = h.Id,
                UsuarioId = h.UsuarioId,
                ModificadoPorUsuarioId = h.ModificadoPorUsuarioId,
                CampoModificado = h.CampoModificado,
                ValorAnterior = h.ValorAnterior,
                ValorNuevo = h.ValorNuevo,
                FechaCambio = h.FechaCambio
            })
            .ToListAsync();
    }

    public async Task<List<PerfilDto>> ListarPerfilesAsync()
    {
        return await _context.Perfiles
            .AsNoTracking()
            .OrderBy(p => p.UsuarioId)
            .Select(p => new PerfilDto
            {
                Id = p.Id,
                UsuarioId = p.UsuarioId,
                NombreCompleto = p.NombreCompleto,
                Correo = p.Correo,
                Telefono = p.Telefono,
                Ciudad = p.Ciudad,
                Direccion = p.Direccion,
                Activo = p.Activo,
                FechaCreacion = p.FechaCreacion,
                FechaActualizacion = p.FechaActualizacion
            })
            .ToListAsync();
    }

    private static PerfilDto MapToDto(Perfil p) => new()
    {
        Id = p.Id,
        UsuarioId = p.UsuarioId,
        NombreCompleto = p.NombreCompleto,
        Correo = p.Correo,
        Telefono = p.Telefono,
        Ciudad = p.Ciudad,
        Direccion = p.Direccion,
        Activo = p.Activo,
        FechaCreacion = p.FechaCreacion,
        FechaActualizacion = p.FechaActualizacion
    };
}
