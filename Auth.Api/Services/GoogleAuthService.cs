using Google.Apis.Auth;

namespace Auth.Api.Services;

public interface IGoogleAuthService
{
    string? GetConfiguredClientId();
    bool IsConfigured();
    Task<GoogleJsonWebSignature.Payload?> ValidateGoogleTokenAsync(string idToken);
}

public class GoogleAuthService : IGoogleAuthService
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<GoogleAuthService> _logger;

    public GoogleAuthService(IConfiguration configuration, ILogger<GoogleAuthService> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    public string? GetConfiguredClientId()
    {
        var clientId = _configuration["Google:ClientId"]?.Trim();
        if (string.IsNullOrWhiteSpace(clientId) ||
            clientId.StartsWith("TU_", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return clientId;
    }

    public bool IsConfigured() => !string.IsNullOrWhiteSpace(GetConfiguredClientId());

    public async Task<GoogleJsonWebSignature.Payload?> ValidateGoogleTokenAsync(string idToken)
    {
        var clientId = GetConfiguredClientId()
            ?? throw new InvalidOperationException("Falta configurar un 'Google:ClientId' válido en appsettings.json, User Secrets o variables de entorno.");

        if (string.IsNullOrWhiteSpace(idToken))
        {
            return null;
        }

        try
        {
            var validationSettings = new GoogleJsonWebSignature.ValidationSettings
            {
                Audience = new[] { clientId }
            };

            // Valida firma criptográfica de Google, issuer ('accounts.google.com' o 'https://accounts.google.com'), audience y expiración
            var payload = await GoogleJsonWebSignature.ValidateAsync(idToken.Trim(), validationSettings);

            // Verificación estricta de correo verificado y sujeto estable 'sub'
            if (!payload.EmailVerified || string.IsNullOrWhiteSpace(payload.Subject) || string.IsNullOrWhiteSpace(payload.Email))
            {
                _logger.LogWarning("Intento de autenticación con Google rechazado: correo no verificado o claims incompletos. Email: {Email}", payload.Email);
                return null;
            }

            return payload;
        }
        catch (InvalidJwtException ex)
        {
            _logger.LogWarning("Token de Google inválido, expirado o manipulado: {Message}", ex.Message);
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al validar token de Google OIDC.");
            return null;
        }
    }
}
