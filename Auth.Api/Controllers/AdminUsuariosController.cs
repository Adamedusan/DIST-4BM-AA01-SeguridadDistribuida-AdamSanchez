using Auth.Api.DTOs;
using Auth.Api.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Auth.Api.Controllers;

[ApiController]
[Route("api/admin/usuarios")]
[Authorize(Roles = "Administrador")]
public class AdminUsuariosController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ILogger<AdminUsuariosController> _logger;

    public AdminUsuariosController(
        UserManager<ApplicationUser> userManager,
        ILogger<AdminUsuariosController> logger)
    {
        _userManager = userManager;
        _logger = logger;
    }

    /// <summary>
    /// Lista todos los usuarios de identidad del sistema comercial con sus roles y estado.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> ListarUsuarios()
    {
        var users = await _userManager.Users.AsNoTracking().OrderBy(u => u.Id).ToListAsync();
        var result = new List<UserSummaryDto>();

        foreach (var u in users)
        {
            result.Add(await MapearResumenUsuarioAsync(u));
        }

        return Ok(result);
    }

    /// <summary>
    /// Consulta el detalle administrativo de un usuario específico por su ID entero.
    /// </summary>
    [HttpGet("{id:int}")]
    public async Task<IActionResult> ObtenerUsuario(int id)
    {
        var user = await _userManager.FindByIdAsync(id.ToString());
        if (user == null)
        {
            return NotFound(new { error = $"Usuario con ID '{id}' no encontrado." });
        }

        return Ok(await MapearResumenUsuarioAsync(user));
    }

    /// <summary>
    /// Modifica el estado activo/deshabilitado de una cuenta.
    /// Protege al último Administrador activo para evitar bloqueo total del sistema.
    /// </summary>
    [HttpPut("{id:int}/estado")]
    public async Task<IActionResult> ModificarEstado(int id, [FromBody] UpdateUserStatusDto dto)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        var user = await _userManager.FindByIdAsync(id.ToString());
        if (user == null)
        {
            return NotFound(new { error = $"Usuario con ID '{id}' no encontrado." });
        }

        var isUserAdmin = await _userManager.IsInRoleAsync(user, "Administrador");

        // REGLA DE SEGURIDAD CRÍTICA: Proteger al último Administrador activo
        if (!dto.IsActive && isUserAdmin && user.IsActive)
        {
            var adminUsers = await _userManager.GetUsersInRoleAsync("Administrador");
            var activeAdminsCount = adminUsers.Count(u => u.IsActive && u.Id != user.Id);

            if (activeAdminsCount == 0)
            {
                _logger.LogWarning("Intento denegado de desactivar al último Administrador activo: {Email}", user.Email);
                return BadRequest(new
                {
                    error = "Operación rechazada: No es posible desactivar al único Administrador activo del sistema comercial."
                });
            }
        }

        user.IsActive = dto.IsActive;
        user.UpdatedAt = DateTime.UtcNow;

        var updateResult = await _userManager.UpdateAsync(user);
        if (!updateResult.Succeeded)
        {
            return BadRequest(new
            {
                error = "No se pudo actualizar el estado del usuario.",
                detalles = updateResult.Errors.Select(e => e.Description)
            });
        }

        _logger.LogInformation("Estado del usuario {Email} cambiado a IsActive={IsActive}", user.Email, user.IsActive);
        return Ok(new { mensaje = "Estado de usuario actualizado correctamente.", id = user.Id, isActive = user.IsActive });
    }

    /// <summary>
    /// Asigna o modifica el rol del usuario (Cliente o Administrador).
    /// Protege al último Administrador activo de perder su rol.
    /// </summary>
    [HttpPost("{id:int}/roles")]
    public async Task<IActionResult> AsignarRol(int id, [FromBody] AssignRoleDto dto)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        var inputRole = dto.Role.Trim();
        string? rolNormalizado = inputRole.Equals("Administrador", StringComparison.OrdinalIgnoreCase)
            ? "Administrador"
            : inputRole.Equals("Cliente", StringComparison.OrdinalIgnoreCase)
                ? "Cliente"
                : null;

        if (rolNormalizado == null)
        {
            return BadRequest(new { error = "Solo se admiten los roles 'Administrador' y 'Cliente'." });
        }

        var user = await _userManager.FindByIdAsync(id.ToString());
        if (user == null)
        {
            return NotFound(new { error = $"Usuario con ID '{id}' no encontrado." });
        }

        var currentRoles = await _userManager.GetRolesAsync(user);

        // Si se va a retirar el rol Administrador, validar que no sea el último activo
        if (currentRoles.Contains("Administrador") && rolNormalizado != "Administrador" && user.IsActive)
        {
            var adminUsers = await _userManager.GetUsersInRoleAsync("Administrador");
            var otherActiveAdmins = adminUsers.Count(u => u.IsActive && u.Id != user.Id);

            if (otherActiveAdmins == 0)
            {
                return BadRequest(new
                {
                    error = "Operación rechazada: No se puede retirar el rol al único Administrador activo del sistema."
                });
            }
        }

        if (currentRoles.Count == 1 && currentRoles[0] == rolNormalizado)
        {
            return Ok(new { mensaje = "El usuario ya posee el rol especificado.", id = user.Id, rol = rolNormalizado });
        }

        var rolesARemover = currentRoles.Where(r => r != rolNormalizado).ToList();
        if (rolesARemover.Count > 0)
        {
            var removeResult = await _userManager.RemoveFromRolesAsync(user, rolesARemover);
            if (!removeResult.Succeeded)
            {
                return BadRequest(new
                {
                    error = "No se pudieron actualizar los roles anteriores del usuario.",
                    detalles = removeResult.Errors.Select(e => e.Description)
                });
            }
        }

        if (!currentRoles.Contains(rolNormalizado))
        {
            var addResult = await _userManager.AddToRoleAsync(user, rolNormalizado);
            if (!addResult.Succeeded)
            {
                return BadRequest(new
                {
                    error = "No se pudo asignar el nuevo rol al usuario.",
                    detalles = addResult.Errors.Select(e => e.Description)
                });
            }
        }

        user.UpdatedAt = DateTime.UtcNow;
        await _userManager.UpdateAsync(user);

        _logger.LogInformation("Rol de usuario {Email} actualizado a {Role}", user.Email, rolNormalizado);
        return Ok(new { mensaje = "Rol asignado correctamente.", id = user.Id, rol = rolNormalizado });
    }

    private async Task<UserSummaryDto> MapearResumenUsuarioAsync(ApplicationUser u)
    {
        var roles = await _userManager.GetRolesAsync(u);
        var isLocked = await _userManager.IsLockedOutAsync(u);
        var lockoutEnd = await _userManager.GetLockoutEndDateAsync(u);

        return new UserSummaryDto
        {
            Id = u.Id,
            Email = u.Email,
            IsActive = u.IsActive,
            LockoutActive = isLocked,
            LockoutEnd = lockoutEnd,
            Roles = roles,
            CreatedAt = u.CreatedAt,
            UpdatedAt = u.UpdatedAt
        };
    }
}
