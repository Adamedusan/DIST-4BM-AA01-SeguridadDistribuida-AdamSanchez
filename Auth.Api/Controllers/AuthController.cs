using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Auth.Api.Data;
using Auth.Api.DTOs;
using Auth.Api.Entities;
using Auth.Api.Services;
using Auth.Api.Services.Exceptions;
using Google.Apis.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Auth.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IJwtTokenService _jwtTokenService;
    private readonly IGoogleAuthService _googleAuthService;
    private readonly IUsuariosClient _usuariosClient;
    private readonly INotificacionesClient _notificacionesClient;
    private readonly AuthDbContext _dbContext;
    private readonly IConfiguration _configuration;
    private readonly ILogger<AuthController> _logger;

    public AuthController(
        UserManager<ApplicationUser> userManager,
        IJwtTokenService jwtTokenService,
        IGoogleAuthService googleAuthService,
        IUsuariosClient usuariosClient,
        INotificacionesClient notificacionesClient,
        AuthDbContext dbContext,
        IConfiguration configuration,
        ILogger<AuthController> logger)
    {
        _userManager = userManager;
        _jwtTokenService = jwtTokenService;
        _googleAuthService = googleAuthService;
        _usuariosClient = usuariosClient;
        _notificacionesClient = notificacionesClient;
        _dbContext = dbContext;
        _configuration = configuration;
        _logger = logger;
    }

    /// <summary>
    /// Expone el Client ID público de Google OAuth 2.0 configurado en el servidor (nunca secretos).
    /// </summary>
    [HttpGet("google-config")]
    [AllowAnonymous]
    public IActionResult ObtenerConfiguracionGoogle()
    {
        var clientId = _googleAuthService.GetConfiguredClientId();
        return Ok(new
        {
            configured = !string.IsNullOrWhiteSpace(clientId),
            clientId = clientId ?? string.Empty
        });
    }

    /// <summary>
    /// Verifica el JWT emitido por Auth.Api y devuelve los claims del usuario autenticado.
    /// </summary>
    [HttpGet("me")]
    [Authorize]
    public IActionResult ObtenerSesionActual()
    {
        var rawUserId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        int? userId = int.TryParse(rawUserId, out var parsedId) ? parsedId : null;
        var email = User.FindFirstValue(ClaimTypes.Email) ?? User.FindFirstValue("email");
        var roles = User.FindAll(ClaimTypes.Role).Select(c => c.Value).Distinct().ToList();

        return Ok(new
        {
            usuarioId = userId,
            email,
            roles
        });
    }

    /// <summary>
    /// Registro seguro de usuario con compensación distribuida si Usuarios.Api falla.
    /// </summary>
    [HttpPost("registro")]
    public async Task<IActionResult> Registrar([FromBody] RegisterDto dto, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        var email = dto.Email.Trim();
        var normalizedEmail = email.ToUpperInvariant();
        var existingUser = await _userManager.FindByEmailAsync(email);
        if (existingUser != null)
        {
            return Conflict(new { error = "El correo electrónico ya se encuentra registrado en el sistema." });
        }

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            NormalizedUserName = normalizedEmail,
            NormalizedEmail = normalizedEmail,
            PhoneNumber = dto.Telefono?.Trim(),
            IsActive = true,
            EmailConfirmed = false,
            CreatedAt = DateTime.UtcNow
        };

        // 1. Crear identidad en AuthDB con hash seguro PBKDF2 (Id entero autoincremental)
        var createResult = await _userManager.CreateAsync(user, dto.Password);
        if (!createResult.Succeeded)
        {
            return BadRequest(new
            {
                error = "No se pudo crear la identidad de usuario.",
                detalles = createResult.Errors.Select(e => e.Description)
            });
        }

        // Asignar rol Cliente predeterminado
        var roleResult = await _userManager.AddToRoleAsync(user, "Cliente");
        if (!roleResult.Succeeded)
        {
            await CompensarUsuarioAsync(user);
            return StatusCode(StatusCodes.Status500InternalServerError, new
            {
                error = "No se pudo asignar el rol Cliente al usuario. La operación fue revertida."
            });
        }

        // 2. Transacción distribuida: invocar creación de perfil en Usuarios.Api
        var perfilDto = new CreateUserProfileDto
        {
            UsuarioId = user.Id,
            NombreCompleto = dto.NombreCompleto.Trim(),
            Correo = email,
            Telefono = dto.Telefono?.Trim(),
            Ciudad = dto.Ciudad?.Trim(),
            Direccion = dto.Direccion?.Trim()
        };

        try
        {
            await _usuariosClient.CrearPerfilAsync(perfilDto, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Fallo al crear perfil en Usuarios.Api. Ejecutando compensación eliminando usuario {UserId}", user.Id);
            await CompensarUsuarioAsync(user);

            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                error = "El servicio de perfiles de usuario (Usuarios.Api) no se encuentra disponible temporalmente o excedió el tiempo límite.",
                mensaje = "La operación fue revertida por consistencia y no se generó ninguna cuenta activa."
            });
        }

        // 3. Notificación asíncrona de bienvenida (si falla Notificaciones.Api no bloquea la cuenta)
        _ = _notificacionesClient.EnviarNotificacionAsync(new SendEmailRequestDto
        {
            UsuarioId = user.Id,
            Destinatario = email,
            TipoNotificacion = "BIENVENIDA",
            Parametros = new Dictionary<string, string>
            {
                { "Nombre", dto.NombreCompleto.Trim() },
                { "Correo", email }
            }
        }, CancellationToken.None);

        var roles = await _userManager.GetRolesAsync(user);
        var authResponse = _jwtTokenService.GenerateToken(user, roles);

        return StatusCode(StatusCodes.Status201Created, authResponse);
    }

    /// <summary>
    /// Login local con verificación de credenciales, estado IsActive, bloqueo por intentos fallidos y emisión de JWT.
    /// </summary>
    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginDto dto)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        var email = dto.Email.Trim();
        var user = await _userManager.FindByEmailAsync(email);
        if (user == null)
        {
            return Unauthorized(new { error = "Credenciales incorrectas o cuenta inexistente." });
        }

        if (!user.IsActive)
        {
            _logger.LogWarning("Intento de login con cuenta desactivada administrativamente: {Email}", email);
            return StatusCode(StatusCodes.Status403Forbidden, new { error = "Su cuenta ha sido deshabilitada por administración comercial." });
        }

        if (await _userManager.IsLockedOutAsync(user))
        {
            var lockoutEnd = await _userManager.GetLockoutEndDateAsync(user);
            _logger.LogWarning("Cuenta bloqueada temporalmente hasta {LockoutEnd}: {Email}", lockoutEnd, email);
            return StatusCode(StatusCodes.Status423Locked, new
            {
                error = "La cuenta se encuentra temporalmente bloqueada por exceso de intentos fallidos.",
                desbloqueoEnUtc = lockoutEnd
            });
        }

        if (string.IsNullOrEmpty(user.PasswordHash))
        {
            return Unauthorized(new
            {
                error = "Esta cuenta utiliza acceso con Google y no tiene contraseña local configurada. Inicie sesión con Google o establezca una contraseña desde la recuperación vinculada a Google."
            });
        }

        var passwordValid = await _userManager.CheckPasswordAsync(user, dto.Password);
        if (!passwordValid)
        {
            await _userManager.AccessFailedAsync(user);
            var isNowLocked = await _userManager.IsLockedOutAsync(user);

            if (isNowLocked)
            {
                var lockoutEnd = await _userManager.GetLockoutEndDateAsync(user);
                _logger.LogWarning("Cuenta bloqueada tras intento fallido: {Email}", email);
                return StatusCode(StatusCodes.Status423Locked, new
                {
                    error = "Cuenta bloqueada por múltiples intentos fallidos consecutivos.",
                    desbloqueoEnUtc = lockoutEnd
                });
            }

            return Unauthorized(new { error = "Credenciales incorrectas o cuenta inexistente." });
        }

        await _userManager.ResetAccessFailedCountAsync(user);

        var roles = await _userManager.GetRolesAsync(user);
        var tokenDto = _jwtTokenService.GenerateToken(user, roles);

        _logger.LogInformation("Inicio de sesión exitoso para usuario {Email}", email);
        return Ok(tokenDto);
    }

    /// <summary>
    /// Acceso con Google OpenID Connect: valida ID Token en servidor, verifica/vincula o registra cuenta + perfil en Usuarios.Api con rol Cliente y emite JWT propio.
    /// </summary>
    [HttpPost("google")]
    public async Task<IActionResult> LoginConGoogle([FromBody] GoogleLoginDto dto, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        GoogleJsonWebSignature.Payload? payload;
        try
        {
            payload = await _googleAuthService.ValidateGoogleTokenAsync(dto.IdToken);
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogError(ex, "Configuración incompleta de Google OAuth.");
            return StatusCode(StatusCodes.Status500InternalServerError, new
            {
                error = "La autenticación con Google no está configurada correctamente en Auth.Api (Google:ClientId)."
            });
        }

        if (payload == null)
        {
            return Unauthorized(new { error = "El ID Token de Google no es válido, ha expirado o el correo no está verificado." });
        }

        var googleSubject = payload.Subject;
        var googleEmail = payload.Email.Trim();
        var nombreGoogle = !string.IsNullOrWhiteSpace(payload.Name) ? payload.Name.Trim() : googleEmail;

        // 1. Buscar si ya existe la vinculación por 'sub' estable en AspNetUserLogins
        var user = await _userManager.FindByLoginAsync("Google", googleSubject);
        if (user != null)
        {
            if (!user.IsActive)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { error = "La cuenta vinculada a este usuario de Google está deshabilitada." });
            }

            var perfilOk = await AsegurarPerfilConRespuestaErrorAsync(new CreateUserProfileDto
            {
                UsuarioId = user.Id,
                NombreCompleto = nombreGoogle,
                Correo = user.Email ?? googleEmail
            }, cancellationToken);

            if (perfilOk != null)
            {
                return perfilOk;
            }

            var rolesExistente = await _userManager.GetRolesAsync(user);
            return Ok(_jwtTokenService.GenerateToken(user, rolesExistente));
        }

        // 2. Verificar si la cuenta ya existe por correo (ej. registrada previamente como Cliente)
        var existingUser = await _userManager.FindByEmailAsync(googleEmail);
        if (existingUser != null)
        {
            if (!existingUser.IsActive)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { error = "La cuenta asociada a este correo está deshabilitada." });
            }

            var esGoogleAdminDesignado = string.Equals(
                _configuration["Seed:GoogleAdminEmail"]?.Trim(),
                googleEmail,
                StringComparison.OrdinalIgnoreCase);

            if (await _userManager.IsInRoleAsync(existingUser, "Administrador") && !esGoogleAdminDesignado)
            {
                _logger.LogWarning("Intento bloqueado de auto-vinculación Google hacia cuenta Administrador: {Email}", googleEmail);
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    error = "Las cuentas administrativas no pueden vincularse automáticamente mediante login externo."
                });
            }

            var existingLogins = await _userManager.GetLoginsAsync(existingUser);
            if (existingLogins.Any(l => l.LoginProvider == "Google" && l.ProviderKey != googleSubject))
            {
                return Conflict(new
                {
                    error = "Esta cuenta ya se encuentra vinculada a otro identificador de Google diferente."
                });
            }

            // Verificar consistencia de perfil en Usuarios.Api antes de vincular en AuthDB
            var perfilOk = await AsegurarPerfilConRespuestaErrorAsync(new CreateUserProfileDto
            {
                UsuarioId = existingUser.Id,
                NombreCompleto = nombreGoogle,
                Correo = existingUser.Email ?? googleEmail
            }, cancellationToken);

            if (perfilOk != null)
            {
                return perfilOk;
            }

            // Asegurar rol Cliente si no tiene rol asignado (preservar Administrador si ya lo posee)
            var rolesActuales = await _userManager.GetRolesAsync(existingUser);
            if (!rolesActuales.Contains("Cliente") && !rolesActuales.Contains("Administrador"))
            {
                await _userManager.AddToRoleAsync(existingUser, "Cliente");
            }

            var linkResult = await _userManager.AddLoginAsync(existingUser, new UserLoginInfo("Google", googleSubject, "Google"));
            if (!linkResult.Succeeded)
            {
                return BadRequest(new
                {
                    error = "No se pudo vincular la cuenta existente con Google.",
                    detalles = linkResult.Errors.Select(e => e.Description)
                });
            }

            if (!existingUser.EmailConfirmed)
            {
                existingUser.EmailConfirmed = true;
            }
            existingUser.UpdatedAt = DateTime.UtcNow;
            await _userManager.UpdateAsync(existingUser);

            var rolesVinculado = await _userManager.GetRolesAsync(existingUser);
            _logger.LogInformation("Cuenta Cliente existente {Email} vinculada exitosamente con Google OIDC.", googleEmail);
            return Ok(_jwtTokenService.GenerateToken(existingUser, rolesVinculado));
        }

        // 3. Crear nuevo usuario con rol Cliente estricto (NUNCA Administrador) y perfil en Usuarios.Api (Id entero autoincremental)
        user = new ApplicationUser
        {
            UserName = googleEmail,
            Email = googleEmail,
            NormalizedUserName = googleEmail.ToUpperInvariant(),
            NormalizedEmail = googleEmail.ToUpperInvariant(),
            EmailConfirmed = true,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        var identityResult = await _userManager.CreateAsync(user);
        if (!identityResult.Succeeded)
        {
            return BadRequest(new
            {
                error = "No se pudo crear la identidad de usuario para Google.",
                detalles = identityResult.Errors.Select(e => e.Description)
            });
        }

        var addRoleResult = await _userManager.AddToRoleAsync(user, "Cliente");
        if (!addRoleResult.Succeeded)
        {
            await CompensarUsuarioAsync(user);
            return StatusCode(StatusCodes.Status500InternalServerError, new
            {
                error = "No se pudo asignar el rol Cliente. La operación fue revertida."
            });
        }

        var loginResult = await _userManager.AddLoginAsync(user, new UserLoginInfo("Google", googleSubject, "Google"));
        if (!loginResult.Succeeded)
        {
            await CompensarUsuarioAsync(user);
            return BadRequest(new { error = "No se pudo vincular la credencial externa de Google." });
        }

        var perfilDto = new CreateUserProfileDto
        {
            UsuarioId = user.Id,
            NombreCompleto = nombreGoogle,
            Correo = googleEmail
        };

        try
        {
            await _usuariosClient.CrearPerfilAsync(perfilDto, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Compensación: eliminando usuario de Google {UserId} por fallo en Usuarios.Api", user.Id);
            await CompensarUsuarioAsync(user);

            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                error = "No se pudo registrar el perfil comercial en Usuarios.Api. La operación fue revertida por consistencia para evitar cuentas huérfanas."
            });
        }

        // Correo de bienvenida (no bloqueante)
        _ = _notificacionesClient.EnviarNotificacionAsync(new SendEmailRequestDto
        {
            UsuarioId = user.Id,
            Destinatario = googleEmail,
            TipoNotificacion = "BIENVENIDA",
            Parametros = new Dictionary<string, string>
            {
                { "Nombre", nombreGoogle },
                { "Correo", googleEmail }
            }
        }, CancellationToken.None);

        var rolesNuevos = await _userManager.GetRolesAsync(user);
        var tokenNuevo = _jwtTokenService.GenerateToken(user, rolesNuevos);

        _logger.LogInformation("Nuevo usuario creado y autenticado con Google OIDC: {Email}", googleEmail);
        return Ok(tokenNuevo);
    }

    /// <summary>
    /// Inicia sesión de recuperación vinculada a Google: valida IdToken, verifica cuenta y perfil activos
    /// y emite credenciales temporales de restablecimiento (UserId + Token de un solo uso) para el propietario verificado.
    /// </summary>
    [HttpPost("recuperar-password/sesion-google")]
    public async Task<IActionResult> IniciarSesionRecuperacionGoogle([FromBody] GoogleLoginDto dto, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        var (user, errorResult) = await ValidarCuentaParaRecuperacionAsync(dto.IdToken, null, cancellationToken);
        if (errorResult != null)
        {
            return errorResult;
        }

        var (rawToken, tokenRecord) = await GenerarTokenRecuperacionUnicoAsync(user!.Id, cancellationToken);

        _logger.LogInformation("Sesión de recuperación verificada con Google iniciada para {Email}", user.Email);
        return Ok(new
        {
            usuarioId = user.Id,
            email = user.Email,
            resetToken = rawToken,
            expiraEnUtc = tokenRecord.ExpiresAt
        });
    }

    /// <summary>
    /// Solicita restablecimiento de contraseña previa autenticación/validación con Google.
    /// Verifica que la cuenta exista, esté activa y posea perfil activo en Usuarios.Api antes de emitir el token y enviarlo por correo.
    /// </summary>
    [HttpPost("recuperar-password")]
    public async Task<IActionResult> SolicitarRecuperacionPassword([FromBody] ForgotPasswordRequestDto dto, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        var (user, errorResult) = await ValidarCuentaParaRecuperacionAsync(dto.IdToken, dto.Email, cancellationToken);
        if (errorResult != null)
        {
            return errorResult;
        }

        var (rawToken, tokenRecord) = await GenerarTokenRecuperacionUnicoAsync(user!.Id, cancellationToken);

        // Construir enlace hacia reset-password.html (index.html es exclusivo para login con Google)
        var frontendUrl = (_configuration["App:FrontendBaseUrl"] ?? "https://localhost:7001").TrimEnd('/');
        var resetLink = $"{frontendUrl}/reset-password.html?userId={user.Id}&token={Uri.EscapeDataString(rawToken)}";

        var enviado = await _notificacionesClient.EnviarNotificacionAsync(new SendEmailRequestDto
        {
            UsuarioId = user.Id,
            Destinatario = user.Email!,
            TipoNotificacion = "RECUPERACION_PASSWORD",
            Parametros = new Dictionary<string, string>
            {
                { "Enlace", resetLink }
            }
        }, cancellationToken);

        if (!enviado)
        {
            // COMPENSACIÓN: si Notificaciones.Api falla o el SMTP falla, revocar/eliminar el token emitido para no dejar tokens huérfanos
            _dbContext.PasswordResetTokens.Remove(tokenRecord);
            await _dbContext.SaveChangesAsync(CancellationToken.None);

            _logger.LogWarning("Fallo en envío de correo de recuperación para {Email}; token revertido sin exponer secretos.", user.Email);
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                error = "No se pudo enviar el correo de recuperación porque Notificaciones.Api no respondió o la configuración SMTP falló. No se dejó ningún token activo."
            });
        }

        return Ok(new
        {
            mensaje = "Identidad verificada con Google. Se ha enviado un enlace seguro de restablecimiento a su correo registrado."
        });
    }

    private async Task<(ApplicationUser? User, IActionResult? ErrorResult)> ValidarCuentaParaRecuperacionAsync(
        string idToken,
        string? emailOpcional,
        CancellationToken cancellationToken)
    {
        GoogleJsonWebSignature.Payload? payload;
        try
        {
            payload = await _googleAuthService.ValidateGoogleTokenAsync(idToken);
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogError(ex, "Configuración incompleta de Google OAuth durante recuperación.");
            return (null, StatusCode(StatusCodes.Status500InternalServerError, new
            {
                error = "La autenticación con Google no está configurada correctamente en Auth.Api (Google:ClientId)."
            }));
        }

        if (payload == null)
        {
            return (null, Unauthorized(new
            {
                error = "Debe autenticarse primero con un ID Token válido y verificado de Google para solicitar recuperación."
            }));
        }

        var googleEmail = payload.Email.Trim();
        if (!string.IsNullOrWhiteSpace(emailOpcional) &&
            !string.Equals(emailOpcional.Trim(), googleEmail, StringComparison.OrdinalIgnoreCase))
        {
            return (null, StatusCode(StatusCodes.Status403Forbidden, new
            {
                error = "El correo ingresado no coincide con la cuenta autenticada en Google."
            }));
        }

        // 1. Verificar que la cuenta ya exista / esté registrada en AuthDB (NO crear cuentas en recuperación)
        var user = await _userManager.FindByLoginAsync("Google", payload.Subject);
        var requiereVincularGoogle = false;

        if (user == null)
        {
            user = await _userManager.FindByEmailAsync(googleEmail);
            if (user == null)
            {
                return (null, NotFound(new
                {
                    error = "No existe una cuenta registrada para este usuario de Google. Debe iniciar sesión primero con Google para crear su cuenta."
                }));
            }

            if (await _userManager.IsInRoleAsync(user, "Administrador"))
            {
                return (null, StatusCode(StatusCodes.Status403Forbidden, new
                {
                    error = "Las cuentas administrativas no permiten recuperación mediante vinculación automática externa."
                }));
            }

            var existingLogins = await _userManager.GetLoginsAsync(user);
            if (existingLogins.Any(l => l.LoginProvider == "Google" && l.ProviderKey != payload.Subject))
            {
                return (null, StatusCode(StatusCodes.Status403Forbidden, new
                {
                    error = "La cuenta está vinculada a otro identificador de Google."
                }));
            }

            requiereVincularGoogle = !existingLogins.Any(l => l.LoginProvider == "Google");
        }

        // 2. Verificar que la cuenta esté activa en AuthDB
        if (!user.IsActive)
        {
            return (null, StatusCode(StatusCodes.Status403Forbidden, new
            {
                error = "La cuenta está deshabilitada administrativamente y no puede restablecer contraseña."
            }));
        }

        // 3. Verificar consistencia del perfil en Usuarios.Api (sin cuentas huérfanas)
        UserProfileStatusDto? perfil;
        try
        {
            perfil = await _usuariosClient.ObtenerPerfilInternoAsync(user.Id, cancellationToken);
        }
        catch (Exception ex) when (ex is ServiceTimeoutException or ServiceUnavailableException)
        {
            _logger.LogError(ex, "Usuarios.Api no responde durante solicitud de recuperación para {UserId}", user.Id);
            return (null, StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                error = "No se pudo verificar el estado de la cuenta en Usuarios.Api porque el servicio no responde."
            }));
        }

        if (perfil == null)
        {
            return (null, Conflict(new
            {
                error = "La cuenta no tiene un perfil sincronizado en Usuarios.Api. Inicie sesión con Google primero para regularizar su perfil."
            }));
        }

        if (!perfil.Activo)
        {
            return (null, StatusCode(StatusCodes.Status403Forbidden, new
            {
                error = "El perfil comercial de la cuenta se encuentra deshabilitado en Usuarios.Api."
            }));
        }

        if (requiereVincularGoogle)
        {
            var linkResult = await _userManager.AddLoginAsync(user, new UserLoginInfo("Google", payload.Subject, "Google"));
            if (!linkResult.Succeeded)
            {
                return (null, BadRequest(new { error = "No se pudo vincular la cuenta con Google antes de emitir el token de recuperación." }));
            }
            user.EmailConfirmed = true;
            user.UpdatedAt = DateTime.UtcNow;
            await _userManager.UpdateAsync(user);
        }

        return (user, null);
    }

    private async Task<(string RawToken, PasswordResetTokenRecord Record)> GenerarTokenRecuperacionUnicoAsync(
        int userId,
        CancellationToken cancellationToken)
    {
        var tokensPrevios = await _dbContext.PasswordResetTokens
            .Where(t => t.UserId == userId && t.UsedAt == null)
            .ToListAsync(cancellationToken);

        foreach (var previo in tokensPrevios)
        {
            previo.UsedAt = DateTime.UtcNow;
        }

        var tokenBytes = RandomNumberGenerator.GetBytes(48);
        var rawToken = Convert.ToBase64String(tokenBytes).Replace("+", "-").Replace("/", "_").TrimEnd('=');
        var tokenHash = ComputeSha256(rawToken);

        var tokenRecord = new PasswordResetTokenRecord
        {
            UserId = userId,
            TokenHash = tokenHash,
            ExpiresAt = DateTime.UtcNow.AddHours(1),
            CreatedAt = DateTime.UtcNow
        };

        _dbContext.PasswordResetTokens.Add(tokenRecord);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return (rawToken, tokenRecord);
    }

    /// <summary>
    /// Valida el token de restablecimiento previa verificación con Google y actualiza la contraseña.
    /// </summary>
    [HttpPost("restablecer-password")]
    public async Task<IActionResult> RestablecerPassword([FromBody] ResetPasswordRequestDto dto, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        // 1. Validar autenticación con Google ANTES de validar o consumir el token de restablecimiento
        GoogleJsonWebSignature.Payload? payload;
        try
        {
            payload = await _googleAuthService.ValidateGoogleTokenAsync(dto.IdToken);
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogError(ex, "Configuración incompleta de Google OAuth durante restablecimiento.");
            return StatusCode(StatusCodes.Status500InternalServerError, new
            {
                error = "La autenticación con Google no está configurada correctamente en Auth.Api (Google:ClientId)."
            });
        }

        if (payload == null)
        {
            return Unauthorized(new
            {
                error = "La validación con Google falló: el ID Token no es válido, expiró o el correo no está verificado."
            });
        }

        // 2. Verificar que la cuenta exista, esté activa y pertenezca al usuario autenticado en Google
        var user = await _userManager.FindByIdAsync(dto.UserId.ToString());
        if (user == null || !user.IsActive)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new
            {
                error = "La cuenta vinculada al enlace no existe o se encuentra deshabilitada."
            });
        }

        var logins = await _userManager.GetLoginsAsync(user);
        var googleVinculado = logins.Any(l => l.LoginProvider == "Google" && l.ProviderKey == payload.Subject);
        if (!googleVinculado || !string.Equals(user.Email, payload.Email, StringComparison.OrdinalIgnoreCase))
        {
            return StatusCode(StatusCodes.Status403Forbidden, new
            {
                error = "La cuenta de Google autenticada no corresponde al propietario de este enlace de recuperación."
            });
        }

        // 3. Verificar que el perfil exista y esté activo en Usuarios.Api
        UserProfileStatusDto? perfil;
        try
        {
            perfil = await _usuariosClient.ObtenerPerfilInternoAsync(user.Id, cancellationToken);
        }
        catch (Exception ex) when (ex is ServiceTimeoutException or ServiceUnavailableException)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                error = "No se pudo verificar el perfil en Usuarios.Api porque el servicio no responde."
            });
        }

        if (perfil == null || !perfil.Activo)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new
            {
                error = "La cuenta no posee un perfil comercial activo en Usuarios.Api."
            });
        }

        // 4. Validar token temporal de un solo uso
        var tokenHash = ComputeSha256(dto.Token.Trim());
        var tokenRecord = await _dbContext.PasswordResetTokens
            .FirstOrDefaultAsync(t => t.UserId == user.Id
                                   && t.TokenHash == tokenHash
                                   && t.UsedAt == null
                                   && t.ExpiresAt > DateTime.UtcNow, cancellationToken);

        if (tokenRecord == null)
        {
            return BadRequest(new
            {
                error = "El enlace de recuperación es inválido, ha expirado o ya ha sido utilizado."
            });
        }

        // 5. Restablecer contraseña con PBKDF2 de ASP.NET Core Identity
        var identityResetToken = await _userManager.GeneratePasswordResetTokenAsync(user);
        var resetResult = await _userManager.ResetPasswordAsync(user, identityResetToken, dto.NewPassword);

        if (!resetResult.Succeeded)
        {
            return BadRequest(new
            {
                error = "No se pudo actualizar la contraseña.",
                detalles = resetResult.Errors.Select(e => e.Description)
            });
        }

        // 6. Marcar token como usado y limpiar bloqueo previo si existiera
        tokenRecord.UsedAt = DateTime.UtcNow;
        user.UpdatedAt = DateTime.UtcNow;

        if (await _userManager.IsLockedOutAsync(user))
        {
            await _userManager.SetLockoutEndDateAsync(user, null);
            await _userManager.ResetAccessFailedCountAsync(user);
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Contraseña restablecida exitosamente con verificación Google para el usuario {UserId}", user.Id);
        return Ok(new
        {
            mensaje = "Contraseña restablecida exitosamente previa validación con Google. Ya puede iniciar sesión."
        });
    }

    private async Task<IActionResult?> AsegurarPerfilConRespuestaErrorAsync(CreateUserProfileDto perfilDto, CancellationToken cancellationToken)
    {
        try
        {
            await _usuariosClient.AsegurarPerfilAsync(perfilDto, cancellationToken);
            return null;
        }
        catch (BusinessRuleException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { error = ex.Message });
        }
        catch (Exception ex) when (ex is ServiceTimeoutException or ServiceUnavailableException)
        {
            _logger.LogError(ex, "Usuarios.Api no responde al verificar/asegurar perfil para {UserId}", perfilDto.UsuarioId);
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                error = "El servicio Usuarios.Api no responde. No se pudo verificar la consistencia del perfil comercial."
            });
        }
    }

    private async Task CompensarUsuarioAsync(ApplicationUser user)
    {
        var compensacionResult = await _userManager.DeleteAsync(user);
        if (!compensacionResult.Succeeded)
        {
            _logger.LogCritical("Fallo grave en compensación: no se pudo eliminar usuario {UserId}. Desactivando de emergencia.", user.Id);
            user.IsActive = false;
            await _userManager.UpdateAsync(user);
        }
    }

    private static string ComputeSha256(string raw)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(raw));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
