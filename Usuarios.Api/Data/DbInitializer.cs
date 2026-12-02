using Microsoft.EntityFrameworkCore;
using Usuarios.Api.Entities;

namespace Usuarios.Api.Data;

public static class DbInitializer
{
    public static async Task SeedAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<UsuariosDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DbInitializer");

        await context.Database.EnsureCreatedAsync();

        if (!await context.Perfiles.AnyAsync(p => p.UsuarioId == 1))
        {
            context.Perfiles.Add(new Perfil
            {
                UsuarioId = 1,
                NombreCompleto = "Administrador Sistema Comercial",
                Correo = "admin@comercial.ec",
                Telefono = "0990000001",
                Ciudad = "Quito",
                Direccion = "Av. Amazonas y Naciones Unidas",
                Activo = true,
                FechaCreacion = DateTime.UtcNow
            });
            logger.LogInformation("Perfil de administrador inicial sembrado en UsuariosDB (UsuarioId=1).");
        }

        if (!await context.Perfiles.AnyAsync(p => p.UsuarioId == 2))
        {
            context.Perfiles.Add(new Perfil
            {
                UsuarioId = 2,
                NombreCompleto = "Juan Pérez",
                Correo = "cliente.demo@comercial.ec",
                Telefono = "0990000002",
                Ciudad = "Guayaquil",
                Direccion = "Cdla. Kennedy Norte",
                Activo = true,
                FechaCreacion = DateTime.UtcNow
            });
            logger.LogInformation("Perfil de cliente demo sembrado en UsuariosDB (UsuarioId=2).");
        }

        await context.SaveChangesAsync();
    }
}
