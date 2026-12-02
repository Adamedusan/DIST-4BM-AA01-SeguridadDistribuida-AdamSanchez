using Auth.Api.Entities;
using Microsoft.AspNetCore.Identity;

namespace Auth.Api.Data;

public static class DbInitializer
{
    public static async Task SeedAsync(IServiceProvider serviceProvider, IConfiguration configuration)
    {
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DbInitializer");

        // Crear base de datos y tablas si no existen
        await context.Database.EnsureCreatedAsync();

        // 1. Roles obligatorios del sistema comercial (Id autoincremental INT)
        string[] roles = ["Administrador", "Cliente"];
        foreach (var roleName in roles)
        {
            if (!await roleManager.RoleExistsAsync(roleName))
            {
                var role = new ApplicationRole(roleName)
                {
                    NormalizedName = roleName.ToUpperInvariant()
                };
                await roleManager.CreateAsync(role);
                logger.LogInformation("Rol de identidad creado: {Role} (Id={RoleId})", roleName, role.Id);
            }
        }

        // 2. Administrador inicial seguro (Id autoincremental: 1 en BD nueva)
        var adminEmail = configuration["Seed:AdminEmail"] ?? "admin@comercial.ec";
        var adminPassword = configuration["Seed:AdminPassword"] ?? "Admin*2026!ComercialEC";

        var adminUser = await userManager.FindByEmailAsync(adminEmail);
        if (adminUser == null)
        {
            adminUser = new ApplicationUser
            {
                UserName = adminEmail,
                Email = adminEmail,
                NormalizedUserName = adminEmail.ToUpperInvariant(),
                NormalizedEmail = adminEmail.ToUpperInvariant(),
                EmailConfirmed = true,
                IsActive = true,
                PhoneNumber = "0990000001",
                PhoneNumberConfirmed = true,
                SecurityStamp = Guid.NewGuid().ToString("D"),
                ConcurrencyStamp = Guid.NewGuid().ToString("D"),
                CreatedAt = DateTime.UtcNow
            };

            var createResult = await userManager.CreateAsync(adminUser, adminPassword);
            if (createResult.Succeeded)
            {
                await userManager.AddToRoleAsync(adminUser, "Administrador");
                logger.LogInformation("Administrador inicial sembrado con éxito: {Email} (Id={UserId})", adminEmail, adminUser.Id);
            }
            else
            {
                logger.LogError("Error al sembrar administrador inicial: {Errors}",
                    string.Join(", ", createResult.Errors.Select(e => e.Description)));
            }
        }
        else if (!await userManager.IsInRoleAsync(adminUser, "Administrador"))
        {
            await userManager.AddToRoleAsync(adminUser, "Administrador");
        }

        // 3. Cliente demo para pruebas (Id autoincremental: 2 en BD nueva)
        var clienteEmail = "cliente.demo@comercial.ec";
        var clienteUser = await userManager.FindByEmailAsync(clienteEmail);
        if (clienteUser == null)
        {
            clienteUser = new ApplicationUser
            {
                UserName = clienteEmail,
                Email = clienteEmail,
                NormalizedUserName = clienteEmail.ToUpperInvariant(),
                NormalizedEmail = clienteEmail.ToUpperInvariant(),
                EmailConfirmed = true,
                IsActive = true,
                PhoneNumber = "0990000002",
                PhoneNumberConfirmed = true,
                SecurityStamp = Guid.NewGuid().ToString("D"),
                ConcurrencyStamp = Guid.NewGuid().ToString("D"),
                CreatedAt = DateTime.UtcNow
            };

            var createClienteResult = await userManager.CreateAsync(clienteUser, "Cliente*2026!DemoEC");
            if (createClienteResult.Succeeded)
            {
                await userManager.AddToRoleAsync(clienteUser, "Cliente");
                logger.LogInformation("Cliente demo sembrado con éxito: {Email} (Id={UserId})", clienteEmail, clienteUser.Id);
            }
        }

        // 4. Administrador designado para acceso con Google OIDC (Id autoincremental)
        var googleAdminEmail = configuration["Seed:GoogleAdminEmail"]?.Trim();
        if (!string.IsNullOrWhiteSpace(googleAdminEmail))
        {
            var googleAdminUser = await userManager.FindByEmailAsync(googleAdminEmail);
            if (googleAdminUser == null)
            {
                googleAdminUser = new ApplicationUser
                {
                    UserName = googleAdminEmail,
                    Email = googleAdminEmail,
                    NormalizedUserName = googleAdminEmail.ToUpperInvariant(),
                    NormalizedEmail = googleAdminEmail.ToUpperInvariant(),
                    EmailConfirmed = true,
                    IsActive = true,
                    SecurityStamp = Guid.NewGuid().ToString("D"),
                    ConcurrencyStamp = Guid.NewGuid().ToString("D"),
                    CreatedAt = DateTime.UtcNow
                };

                var createGoogleAdmin = await userManager.CreateAsync(googleAdminUser);
                if (createGoogleAdmin.Succeeded)
                {
                    await userManager.AddToRoleAsync(googleAdminUser, "Administrador");
                    logger.LogInformation("Administrador Google sembrado con éxito: {Email} (Id={UserId})", googleAdminEmail, googleAdminUser.Id);
                }
            }
            else
            {
                if (await userManager.IsInRoleAsync(googleAdminUser, "Cliente"))
                {
                    await userManager.RemoveFromRoleAsync(googleAdminUser, "Cliente");
                }
                if (!await userManager.IsInRoleAsync(googleAdminUser, "Administrador"))
                {
                    await userManager.AddToRoleAsync(googleAdminUser, "Administrador");
                    logger.LogInformation("Usuario {Email} promovido al rol Administrador.", googleAdminEmail);
                }
            }
        }
    }
}
