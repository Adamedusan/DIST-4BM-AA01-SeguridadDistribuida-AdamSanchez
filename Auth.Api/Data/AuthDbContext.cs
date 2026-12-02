using Auth.Api.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Auth.Api.Data;

public class AuthDbContext : IdentityDbContext<ApplicationUser, ApplicationRole, int>
{
    public AuthDbContext(DbContextOptions<AuthDbContext> options) : base(options)
    {
    }

    public DbSet<PasswordResetTokenRecord> PasswordResetTokens => Set<PasswordResetTokenRecord>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>(entity =>
        {
            entity.ToTable("AspNetUsers", "dbo");
            entity.Property(u => u.Id).ValueGeneratedOnAdd();
            entity.Property(u => u.UserName).HasMaxLength(256);
            entity.Property(u => u.NormalizedUserName).HasMaxLength(256);
            entity.Property(u => u.Email).HasMaxLength(256);
            entity.Property(u => u.NormalizedEmail).HasMaxLength(256);
            entity.Property(u => u.PhoneNumber).HasMaxLength(256);

            entity.Property(u => u.IsActive).IsRequired().HasDefaultValue(true);
            entity.Property(u => u.CreatedAt).IsRequired().HasDefaultValueSql("SYSUTCDATETIME()");
            entity.Property(u => u.UpdatedAt).IsRequired(false);
        });

        builder.Entity<ApplicationRole>(entity =>
        {
            entity.ToTable("AspNetRoles", "dbo");
            entity.Property(r => r.Id).ValueGeneratedOnAdd();
            entity.Property(r => r.Name).HasMaxLength(256);
            entity.Property(r => r.NormalizedName).HasMaxLength(256);
        });

        builder.Entity<IdentityUserRole<int>>(entity =>
        {
            entity.ToTable("AspNetUserRoles", "dbo");
            entity.HasKey(r => new { r.UserId, r.RoleId });
        });

        builder.Entity<IdentityUserLogin<int>>(entity =>
        {
            entity.ToTable("AspNetUserLogins", "dbo");
            entity.HasKey(l => new { l.LoginProvider, l.ProviderKey });
            entity.Property(l => l.LoginProvider).HasMaxLength(450);
            entity.Property(l => l.ProviderKey).HasMaxLength(450);
        });

        builder.Entity<IdentityUserClaim<int>>(entity =>
        {
            entity.ToTable("AspNetUserClaims", "dbo");
        });

        builder.Entity<IdentityUserToken<int>>(entity =>
        {
            entity.ToTable("AspNetUserTokens", "dbo");
            entity.HasKey(t => new { t.UserId, t.LoginProvider, t.Name });
            entity.Property(t => t.LoginProvider).HasMaxLength(450);
            entity.Property(t => t.Name).HasMaxLength(450);
        });

        builder.Entity<IdentityRoleClaim<int>>(entity =>
        {
            entity.ToTable("AspNetRoleClaims", "dbo");
        });

        builder.Entity<PasswordResetTokenRecord>(entity =>
        {
            entity.ToTable("PasswordResetTokens", "dbo");
            entity.HasKey(t => t.Id);
            entity.Property(t => t.Id).ValueGeneratedOnAdd();
            entity.Property(t => t.UserId).IsRequired();
            entity.Property(t => t.TokenHash).IsRequired().HasMaxLength(256);
            entity.Property(t => t.ExpiresAt).IsRequired();
            entity.Property(t => t.UsedAt).IsRequired(false);
            entity.Property(t => t.CreatedAt).IsRequired().HasDefaultValueSql("SYSUTCDATETIME()");

            entity.HasOne(t => t.User)
                  .WithMany(u => u.PasswordResetTokens)
                  .HasForeignKey(t => t.UserId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(t => t.UserId).HasDatabaseName("IX_PasswordResetTokens_UserId");
        });
    }
}
