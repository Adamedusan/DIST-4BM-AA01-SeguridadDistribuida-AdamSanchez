using System.ComponentModel.DataAnnotations;

namespace Auth.Api.DTOs;

public class RegisterDto
{
    [Required(ErrorMessage = "El nombre completo es obligatorio.")]
    [StringLength(150, ErrorMessage = "El nombre no puede superar los 150 caracteres.")]
    public string NombreCompleto { get; set; } = string.Empty;

    [Required(ErrorMessage = "El correo electrónico es obligatorio.")]
    [EmailAddress(ErrorMessage = "El formato de correo no es válido.")]
    [StringLength(256)]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "La contraseña es obligatoria.")]
    [MinLength(8, ErrorMessage = "La contraseña debe tener al menos 8 caracteres.")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "La confirmación de contraseña es obligatoria.")]
    [Compare(nameof(Password), ErrorMessage = "Las contraseñas no coinciden.")]
    public string ConfirmPassword { get; set; } = string.Empty;

    [StringLength(30)]
    public string? Telefono { get; set; }

    [StringLength(100)]
    public string? Ciudad { get; set; }

    [StringLength(250)]
    public string? Direccion { get; set; }
}

public class LoginDto
{
    [Required(ErrorMessage = "El correo electrónico es obligatorio.")]
    [EmailAddress(ErrorMessage = "El formato de correo no es válido.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "La contraseña es obligatoria.")]
    public string Password { get; set; } = string.Empty;
}

public class GoogleLoginDto
{
    [Required(ErrorMessage = "El ID Token de Google es obligatorio.")]
    public string IdToken { get; set; } = string.Empty;
}

public class AuthResponseDto
{
    public string Token { get; set; } = string.Empty;
    public DateTime Expiracion { get; set; }
    public int UsuarioId { get; set; }
    public string Email { get; set; } = string.Empty;
    public IList<string> Roles { get; set; } = new List<string>();
}

public class ForgotPasswordRequestDto
{
    [Required(ErrorMessage = "El ID Token de Google es obligatorio para verificar su identidad antes de solicitar la recuperación.")]
    public string IdToken { get; set; } = string.Empty;

    [EmailAddress(ErrorMessage = "El formato de correo no es válido.")]
    public string? Email { get; set; }
}

public class ResetPasswordRequestDto
{
    [Required(ErrorMessage = "El ID Token de Google es obligatorio para validar el restablecimiento de contraseña.")]
    public string IdToken { get; set; } = string.Empty;

    [Range(1, int.MaxValue, ErrorMessage = "El identificador de usuario debe ser un entero positivo.")]
    public int UserId { get; set; }

    [Required(ErrorMessage = "El token de recuperación es obligatorio.")]
    public string Token { get; set; } = string.Empty;

    [Required(ErrorMessage = "La nueva contraseña es obligatoria.")]
    [MinLength(8, ErrorMessage = "La nueva contraseña debe tener al menos 8 caracteres.")]
    public string NewPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Debe confirmar la nueva contraseña.")]
    [Compare(nameof(NewPassword), ErrorMessage = "Las contraseñas no coinciden.")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public class UserSummaryDto
{
    public int Id { get; set; }
    public string? Email { get; set; }
    public bool IsActive { get; set; }
    public bool LockoutActive { get; set; }
    public DateTimeOffset? LockoutEnd { get; set; }
    public IList<string> Roles { get; set; } = new List<string>();
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

public class UpdateUserStatusDto
{
    [Required]
    public bool IsActive { get; set; }
}

public class AssignRoleDto
{
    [Required(ErrorMessage = "El nombre del rol es obligatorio.")]
    public string Role { get; set; } = string.Empty; // "Administrador" o "Cliente"
}

public class CreateUserProfileDto
{
    public int UsuarioId { get; set; }
    public string NombreCompleto { get; set; } = string.Empty;
    public string Correo { get; set; } = string.Empty;
    public string? Telefono { get; set; }
    public string? Ciudad { get; set; }
    public string? Direccion { get; set; }
}

public class SendEmailRequestDto
{
    public int? UsuarioId { get; set; }
    public string Destinatario { get; set; } = string.Empty;
    public string TipoNotificacion { get; set; } = string.Empty; // BIENVENIDA, RECUPERACION_PASSWORD
    public Dictionary<string, string> Parametros { get; set; } = new();
}

public class UserProfileStatusDto
{
    public int Id { get; set; }
    public int UsuarioId { get; set; }
    public string NombreCompleto { get; set; } = string.Empty;
    public string Correo { get; set; } = string.Empty;
    public bool Activo { get; set; }
}
