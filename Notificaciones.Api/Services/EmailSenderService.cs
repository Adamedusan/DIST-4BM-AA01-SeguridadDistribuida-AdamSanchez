using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace Notificaciones.Api.Services;

public interface IEmailSenderService
{
    Task EnviarCorreoRealAsync(string destinatario, string asunto, string cuerpoHtml, CancellationToken cancellationToken = default);
}

public class EmailSenderService : IEmailSenderService
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<EmailSenderService> _logger;

    public EmailSenderService(IConfiguration configuration, ILogger<EmailSenderService> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    public async Task EnviarCorreoRealAsync(string destinatario, string asunto, string cuerpoHtml, CancellationToken cancellationToken = default)
    {
        var host = _configuration["Smtp:Host"] ?? "smtp.gmail.com";
        var port = int.TryParse(_configuration["Smtp:Port"], out var p) ? p : 587;
        var user = _configuration["Smtp:User"]?.Trim();
        var password = _configuration["Smtp:Password"]?.Trim();
        var isLocalSmtp = string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase)
            || string.Equals(host, "127.0.0.1", StringComparison.OrdinalIgnoreCase);

        if (!isLocalSmtp && string.IsNullOrWhiteSpace(user))
        {
            throw new InvalidOperationException("Falta configurar 'Smtp:User' en appsettings.json o User Secrets.");
        }

        if (!isLocalSmtp && (string.IsNullOrWhiteSpace(password) || password.StartsWith("TU_", StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException("Falta configurar una contraseña de aplicación SMTP válida en 'Smtp:Password'.");
        }

        var fromEmail = _configuration["Smtp:FromEmail"] ?? user ?? "noreply@comercial.ec";
        var fromName = _configuration["Smtp:FromName"] ?? "Sistema Comercial Ecuador";
        var useSsl = bool.TryParse(_configuration["Smtp:UseSsl"], out var ssl) && ssl;

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(fromName, fromEmail));
        message.To.Add(MailboxAddress.Parse(destinatario));
        message.Subject = asunto;

        var bodyBuilder = new BodyBuilder
        {
            HtmlBody = cuerpoHtml
        };
        message.Body = bodyBuilder.ToMessageBody();

        using var client = new SmtpClient
        {
            Timeout = 10000 // 10 segundos máximo para evitar bloqueos prolongados
        };

        // REGLA DE SEGURIDAD: Nunca loguear contenido HTML que contenga tokens ni contraseñas
        _logger.LogInformation("Iniciando conexión SMTP con {Host}:{Port} para destinatario {Destinatario}",
            host, port, destinatario);

        var secureSocketOptions = useSsl
            ? SecureSocketOptions.SslOnConnect
            : SecureSocketOptions.StartTlsWhenAvailable;

        await client.ConnectAsync(host, port, secureSocketOptions, cancellationToken);
        if (!string.IsNullOrWhiteSpace(user) && !string.IsNullOrWhiteSpace(password))
        {
            await client.AuthenticateAsync(user, password, cancellationToken);
        }
        await client.SendAsync(message, cancellationToken);
        await client.DisconnectAsync(true, cancellationToken);

        _logger.LogInformation("Correo enviado satisfactoriamente vía SMTP a {Destinatario}", destinatario);
    }
}
