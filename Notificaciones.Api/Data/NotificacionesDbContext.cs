using Microsoft.EntityFrameworkCore;
using Notificaciones.Api.Entities;

namespace Notificaciones.Api.Data;

public class NotificacionesDbContext : DbContext
{
    public NotificacionesDbContext(DbContextOptions<NotificacionesDbContext> options) : base(options)
    {
    }

    public DbSet<PlantillaCorreo> PlantillasCorreo => Set<PlantillaCorreo>();
    public DbSet<EnvioCorreo> EnviosCorreo => Set<EnvioCorreo>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<PlantillaCorreo>(entity =>
        {
            entity.ToTable("PlantillasCorreo", "dbo");
            entity.HasKey(p => p.Id);
            entity.Property(p => p.Id).ValueGeneratedOnAdd();
            entity.Property(p => p.Codigo).IsRequired().HasMaxLength(50);
            entity.HasIndex(p => p.Codigo).IsUnique();

            entity.Property(p => p.Asunto).IsRequired().HasMaxLength(200);
            entity.Property(p => p.CuerpoHtml).IsRequired();
            entity.Property(p => p.Activa).IsRequired().HasDefaultValue(true);
            entity.Property(p => p.FechaCreacion).IsRequired().HasDefaultValueSql("SYSUTCDATETIME()");
        });

        modelBuilder.Entity<EnvioCorreo>(entity =>
        {
            entity.ToTable("EnviosCorreo", "dbo");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedOnAdd();
            entity.Property(e => e.UsuarioId).IsRequired(false);
            entity.Property(e => e.Destinatario).IsRequired().HasMaxLength(256);
            entity.Property(e => e.TipoNotificacion).IsRequired().HasMaxLength(50);
            entity.Property(e => e.Asunto).IsRequired().HasMaxLength(200);
            entity.Property(e => e.EstadoEnvio).IsRequired().HasMaxLength(30);
            entity.Property(e => e.Proveedor).IsRequired().HasMaxLength(50).HasDefaultValue("SMTP");
            entity.Property(e => e.DetalleError).HasMaxLength(500);
            entity.Property(e => e.FechaIntento).IsRequired().HasDefaultValueSql("SYSUTCDATETIME()");
            entity.Property(e => e.FechaEnvio).IsRequired(false);

            entity.HasIndex(e => e.Destinatario).HasDatabaseName("IX_EnviosCorreo_Destinatario");
            entity.HasIndex(e => e.FechaIntento).HasDatabaseName("IX_EnviosCorreo_FechaIntento");
        });
    }
}
