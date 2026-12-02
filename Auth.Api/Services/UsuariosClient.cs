using System.Net;
using System.Net.Http.Json;
using Auth.Api.DTOs;
using Auth.Api.Services.Exceptions;

namespace Auth.Api.Services;

public interface IUsuariosClient
{
    Task<bool> CrearPerfilAsync(CreateUserProfileDto dto, CancellationToken cancellationToken = default);
    Task<UserProfileStatusDto?> ObtenerPerfilInternoAsync(int usuarioId, CancellationToken cancellationToken = default);
    Task<bool> AsegurarPerfilAsync(CreateUserProfileDto dto, CancellationToken cancellationToken = default);
}

public class UsuariosClient : IUsuariosClient
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<UsuariosClient> _logger;

    public UsuariosClient(HttpClient httpClient, ILogger<UsuariosClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task<bool> CrearPerfilAsync(CreateUserProfileDto dto, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Enviando creación de perfil a Usuarios.Api para UsuarioId: {UsuarioId}", dto.UsuarioId);

            var response = await _httpClient.PostAsJsonAsync("/api/perfiles", dto, cancellationToken);

            if (response.IsSuccessStatusCode || response.StatusCode == HttpStatusCode.Conflict)
            {
                _logger.LogInformation("Perfil registrado/confirmado en Usuarios.Api para UsuarioId: {UsuarioId}", dto.UsuarioId);
                return true;
            }

            var errorBody = await response.Content.ReadAsStringAsync(cancellationToken);
            _logger.LogWarning("Usuarios.Api rechazó la creación de perfil. StatusCode: {StatusCode}, Detalle: {Error}",
                response.StatusCode, errorBody);

            throw new ServiceUnavailableException("Usuarios.Api",
                $"Usuarios.Api respondió con código {(int)response.StatusCode}: {response.ReasonPhrase}",
                (int)response.StatusCode);
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogError(ex, "Timeout al comunicarse con Usuarios.Api para UsuarioId: {UsuarioId}", dto.UsuarioId);
            throw new ServiceTimeoutException("Usuarios.Api", "El servicio de perfiles no respondió dentro del tiempo límite establecido (timeout).", ex);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Fallo de conexión HTTP con Usuarios.Api para UsuarioId: {UsuarioId}", dto.UsuarioId);
            throw new ServiceUnavailableException("Usuarios.Api", "No se pudo establecer conexión con el servicio de perfiles.", ex);
        }
    }

    public async Task<UserProfileStatusDto?> ObtenerPerfilInternoAsync(int usuarioId, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.GetAsync($"/api/perfiles/interno/{usuarioId}", cancellationToken);

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }

            if (response.IsSuccessStatusCode)
            {
                return await response.Content.ReadFromJsonAsync<UserProfileStatusDto>(cancellationToken: cancellationToken);
            }

            var errorBody = await response.Content.ReadAsStringAsync(cancellationToken);
            _logger.LogWarning("Error al consultar perfil interno en Usuarios.Api. StatusCode: {StatusCode}, Detalle: {Error}",
                response.StatusCode, errorBody);

            throw new ServiceUnavailableException("Usuarios.Api",
                $"Usuarios.Api respondió con código {(int)response.StatusCode} al verificar el perfil.",
                (int)response.StatusCode);
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogError(ex, "Timeout al consultar perfil en Usuarios.Api para UsuarioId: {UsuarioId}", usuarioId);
            throw new ServiceTimeoutException("Usuarios.Api", "El servicio de perfiles no respondió dentro del tiempo límite establecido (timeout).", ex);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Fallo de conexión HTTP al consultar Usuarios.Api para UsuarioId: {UsuarioId}", usuarioId);
            throw new ServiceUnavailableException("Usuarios.Api", "No se pudo establecer conexión con el servicio de perfiles.", ex);
        }
    }

    public async Task<bool> AsegurarPerfilAsync(CreateUserProfileDto dto, CancellationToken cancellationToken = default)
    {
        var perfilExistente = await ObtenerPerfilInternoAsync(dto.UsuarioId, cancellationToken);
        if (perfilExistente != null)
        {
            if (!perfilExistente.Activo)
            {
                throw new BusinessRuleException("El perfil comercial asociado a esta cuenta se encuentra deshabilitado en Usuarios.Api.");
            }

            return true;
        }

        return await CrearPerfilAsync(dto, cancellationToken);
    }
}
