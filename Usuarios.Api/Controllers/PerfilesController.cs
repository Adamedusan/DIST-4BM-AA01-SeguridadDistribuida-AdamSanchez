using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Usuarios.Api.DTOs;
using Usuarios.Api.Services;

namespace Usuarios.Api.Controllers;

[ApiController]
[Route("api/perfiles")]
public class PerfilesController : ControllerBase
{
    private const string ApiKeyHeaderName = "X-Internal-Api-Key";
    private readonly IPerfilService _perfilService;
    private readonly IConfiguration _configuration;
    private readonly ILogger<PerfilesController> _logger;

    public PerfilesController(
        IPerfilService perfilService,
        IConfiguration configuration,
        ILogger<PerfilesController> logger)
    {
        _perfilService = perfilService;
        _configuration = configuration;
        _logger = logger;
    }

    /// <summary>
    /// Creación de perfil para un UsuarioId entero. Invocado internamente por Auth.Api (X-Internal-Api-Key) o por Administrador.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> CrearPerfil([FromBody] CrearPerfilDto dto)
    {
        var apiKeyValidation = ValidarApiKeyInternaSiPresente();
        if (apiKeyValidation == ApiKeyStatus.Invalid)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { error = "Clave interna 'X-Internal-Api-Key' inválida." });
        }

        if (apiKeyValidation == ApiKeyStatus.Missing)
        {
            if (User.Identity?.IsAuthenticated != true)
            {
                return Unauthorized(new { error = "Se requiere autenticación JWT de Administrador o clave interna 'X-Internal-Api-Key'." });
            }

            if (!User.IsInRole("Administrador"))
            {
                return Forbid();
            }
        }

        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        try
        {
            var perfil = await _perfilService.CrearPerfilAsync(dto);
            return CreatedAtAction(nameof(ObtenerPerfil), new { usuarioId = perfil.UsuarioId }, perfil);
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex, "Intento duplicado de creación de perfil para UsuarioId: {UsuarioId}", dto.UsuarioId);
            return Conflict(new { error = ex.Message });
        }
    }

    /// <summary>
    /// Verificación interna de existencia/estado de perfil para comunicación servicio a servicio desde Auth.Api.
    /// </summary>
    [HttpGet("interno/{usuarioId:int}")]
    [ApiExplorerSettings(IgnoreApi = true)]
    public async Task<IActionResult> ObtenerPerfilInterno(int usuarioId)
    {
        var status = ValidarApiKeyInternaSiPresente();
        if (status == ApiKeyStatus.Missing)
        {
            return Unauthorized(new { error = "El encabezado 'X-Internal-Api-Key' es obligatorio." });
        }

        if (status == ApiKeyStatus.Invalid)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { error = "Clave interna inválida." });
        }

        var perfil = await _perfilService.ObtenerPorUsuarioIdAsync(usuarioId);
        if (perfil == null)
        {
            return NotFound(new { error = $"No se encontró perfil para el UsuarioId '{usuarioId}'." });
        }

        return Ok(perfil);
    }

    /// <summary>
    /// Consulta de perfil por UsuarioId entero.
    /// Solo el propietario del perfil o un Administrador pueden consultar los datos.
    /// </summary>
    [HttpGet("{usuarioId:int}")]
    [Authorize]
    public async Task<IActionResult> ObtenerPerfil(int usuarioId)
    {
        if (!TienePermisoSobreUsuario(usuarioId))
        {
            _logger.LogWarning("Acceso denegado (403): Usuario {User} intentó consultar perfil ajeno {TargetUser}",
                ObtenerUsuarioIdActual(), usuarioId);
            return Forbid();
        }

        var perfil = await _perfilService.ObtenerPorUsuarioIdAsync(usuarioId);
        if (perfil == null)
        {
            return NotFound(new { error = $"No se encontró perfil para el UsuarioId '{usuarioId}'." });
        }

        return Ok(perfil);
    }

    /// <summary>
    /// Actualización de perfil con auditoría automática en HistorialCambiosPerfil.
    /// Solo el propietario o un Administrador pueden editar.
    /// </summary>
    [HttpPut("{usuarioId:int}")]
    [Authorize]
    public async Task<IActionResult> ActualizarPerfil(int usuarioId, [FromBody] ActualizarPerfilDto dto)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        if (!TienePermisoSobreUsuario(usuarioId))
        {
            _logger.LogWarning("Acceso denegado (403): Usuario {User} intentó editar perfil ajeno {TargetUser}",
                ObtenerUsuarioIdActual(), usuarioId);
            return Forbid();
        }

        var currentUserId = ObtenerUsuarioIdActual() ?? usuarioId;
        var esAdministrador = User.IsInRole("Administrador");

        try
        {
            var perfilActualizado = await _perfilService.ActualizarPerfilAsync(usuarioId, dto, currentUserId, esAdministrador);
            return Ok(perfilActualizado);
        }
        catch (UnauthorizedAccessException ex)
        {
            _logger.LogWarning("Operación administrativa denegada (403) para usuario {User} en perfil {TargetUser}: {Message}",
                currentUserId, usuarioId, ex.Message);
            return StatusCode(StatusCodes.Status403Forbidden, new { error = ex.Message });
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { error = ex.Message });
        }
    }

    /// <summary>
    /// Consulta el historial de cambios auditados del perfil.
    /// </summary>
    [HttpGet("{usuarioId:int}/historial")]
    [Authorize]
    public async Task<IActionResult> ObtenerHistorial(int usuarioId)
    {
        if (!TienePermisoSobreUsuario(usuarioId))
        {
            return Forbid();
        }

        var historial = await _perfilService.ObtenerHistorialAsync(usuarioId);
        return Ok(historial);
    }

    /// <summary>
    /// Listado global de perfiles comerciales (exclusivo para Administrador).
    /// </summary>
    [HttpGet]
    [Authorize(Roles = "Administrador")]
    public async Task<IActionResult> ListarTodos()
    {
        var perfiles = await _perfilService.ListarPerfilesAsync();
        return Ok(perfiles);
    }

    private enum ApiKeyStatus
    {
        Missing,
        Valid,
        Invalid
    }

    private ApiKeyStatus ValidarApiKeyInternaSiPresente()
    {
        if (!Request.Headers.TryGetValue(ApiKeyHeaderName, out var extractedKey))
        {
            return ApiKeyStatus.Missing;
        }

        var configuredKey = _configuration["InternalSecurity:ApiKey"];
        if (string.IsNullOrWhiteSpace(configuredKey))
        {
            return ApiKeyStatus.Invalid;
        }

        var expectedBytes = Encoding.UTF8.GetBytes(configuredKey);
        var actualBytes = Encoding.UTF8.GetBytes(extractedKey.ToString());

        return CryptographicOperations.FixedTimeEquals(expectedBytes, actualBytes)
            ? ApiKeyStatus.Valid
            : ApiKeyStatus.Invalid;
    }

    private bool TienePermisoSobreUsuario(int targetUsuarioId)
    {
        if (User.IsInRole("Administrador"))
        {
            return true;
        }

        var currentUserId = ObtenerUsuarioIdActual();
        return currentUserId.HasValue && currentUserId.Value == targetUsuarioId;
    }

    private int? ObtenerUsuarioIdActual()
    {
        var raw = User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub");

        return int.TryParse(raw, out var id) ? id : null;
    }
}
