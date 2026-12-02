using Microsoft.EntityFrameworkCore;
using Usuarios.Api.Entities;

namespace Usuarios.Api.Data;

public class UsuariosDbContext : DbContext
{
    public UsuariosDbContext(DbContextOptions<UsuariosDbContext> options) : base(options)
    {
    }

    public DbSet<Perfil> Perfiles => Set<Perfil>();
    public DbSet<HistorialCambiosPerfil> HistorialCambiosPerfil => Set<HistorialCambiosPerfil>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Perfil>(entity =>
        {
            entity.ToTable("Perfiles", "dbo");
            entity.HasKey(p => p.Id);
            entity.Property(p => p.Id).ValueGeneratedOnAdd();
            entity.Property(p => p.UsuarioId).IsRequired();
            entity.HasIndex(p => p.UsuarioId).IsUnique();

            entity.Property(p => p.NombreCompleto).IsRequired().HasMaxLength(150);
            entity.Property(p => p.Correo).IsRequired().HasMaxLength(256);
            entity.HasIndex(p => p.Correo).HasDatabaseName("IX_Perfiles_Correo");

            entity.Property(p => p.Telefono).HasMaxLength(30);
            entity.Property(p => p.Ciudad).HasMaxLength(100);
            entity.Property(p => p.Direccion).HasMaxLength(250);
            entity.Property(p => p.Activo).IsRequired().HasDefaultValue(true);
            entity.Property(p => p.FechaCreacion).IsRequired().HasDefaultValueSql("SYSUTCDATETIME()");
            entity.Property(p => p.FechaActualizacion).IsRequired(false);
        });

        modelBuilder.Entity<HistorialCambiosPerfil>(entity =>
        {
            entity.ToTable("HistorialCambiosPerfil", "dbo");
            entity.HasKey(h => h.Id);
            entity.Property(h => h.Id).ValueGeneratedOnAdd();
            entity.Property(h => h.UsuarioId).IsRequired();
            entity.Property(h => h.ModificadoPorUsuarioId).IsRequired();
            entity.Property(h => h.CampoModificado).IsRequired().HasMaxLength(100);
            entity.Property(h => h.ValorAnterior).HasMaxLength(250);
            entity.Property(h => h.ValorNuevo).HasMaxLength(250);
            entity.Property(h => h.FechaCambio).IsRequired().HasDefaultValueSql("SYSUTCDATETIME()");

            entity.HasIndex(h => h.UsuarioId).HasDatabaseName("IX_HistorialCambiosPerfil_UsuarioId");
        });
    }
}
