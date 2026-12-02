using System;
using Microsoft.AspNetCore.Identity;

namespace Auth.Api.Entities;

public class ApplicationUser : IdentityUser<int>
{
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    public virtual ICollection<PasswordResetTokenRecord> PasswordResetTokens { get; set; }
        = new List<PasswordResetTokenRecord>();
}
