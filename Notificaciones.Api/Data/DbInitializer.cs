using Microsoft.EntityFrameworkCore;
using Notificaciones.Api.Entities;

namespace Notificaciones.Api.Data;

public static class DbInitializer
{
    public static async Task SeedAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<NotificacionesDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DbInitializer");

        await context.Database.EnsureCreatedAsync();

        if (!await context.PlantillasCorreo.AnyAsync(p => p.Codigo == "BIENVENIDA"))
        {
            context.PlantillasCorreo.Add(new PlantillaCorreo
            {
                Codigo = "BIENVENIDA",
                Asunto = "Bienvenido al Sistema Distribuido Comercial - Ecuador",
                CuerpoHtml = @"<div style='font-family: Arial, sans-serif; color: #333;'>
                    <h2>¡Bienvenido al Sistema de Gestión Comercial, {{Nombre}}!</h2>
                    <p>Tu cuenta ha sido creada exitosamente con el correo <strong>{{Correo}}</strong>.</p>
                    <p>Ya puedes acceder a los módulos de Catálogo, Inventario y Pedidos.</p>
                    <hr />
                    <small>Este es un mensaje automático de seguridad. Por favor no responder a este correo.</small>
                </div>",
                Activa = true,
                FechaCreacion = DateTime.UtcNow
            });
            logger.LogInformation("Plantilla 'BIENVENIDA' sembrada.");
        }

        if (!await context.PlantillasCorreo.AnyAsync(p => p.Codigo == "RECUPERACION_PASSWORD"))
        {
            context.PlantillasCorreo.Add(new PlantillaCorreo
            {
                Codigo = "RECUPERACION_PASSWORD",
                Asunto = "Recuperación de contraseña - Sistema Comercial",
                CuerpoHtml = @"<div style='font-family: Arial, sans-serif; color: #333;'>
                    <h2>Solicitud de Restablecimiento de Contraseña</h2>
                    <p>Hemos recibido una solicitud para cambiar tu contraseña en el Sistema Comercial.</p>
                    <p>Para crear una nueva contraseña segura, haz clic en el siguiente botón:</p>
                    <p style='margin: 20px 0;'>
                        <a href='{{Enlace}}' style='background-color: #007bff; color: white; padding: 10px 20px; text-decoration: none; border-radius: 4px; display: inline-block;'>
                            Restablecer Contraseña
                        </a>
                    </p>
                    <p>O copia y pega este enlace en tu navegador:</p>
                    <p><a href='{{Enlace}}'>{{Enlace}}</a></p>
                    <p><em>Este enlace tiene una vigencia limitada de 1 hora y sólo puede usarse una vez.</em></p>
                    <p>Si no realizaste esta solicitud, puedes ignorar este correo de forma segura.</p>
                </div>",
                Activa = true,
                FechaCreacion = DateTime.UtcNow
            });
            logger.LogInformation("Plantilla 'RECUPERACION_PASSWORD' sembrada.");
        }

        await context.SaveChangesAsync();
    }
}
