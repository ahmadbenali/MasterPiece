using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NorthBank.Web.Models;

namespace NorthBank.Web.Data.Configurations;

public class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> b)
    {
        b.ToTable("Users", t =>
        {
            t.HasCheckConstraint("CK_Users_Role", "[Role] IN (N'Customer', N'Admin', N'Manager')");
            t.HasCheckConstraint("CK_Users_Status", "[Status] IN (N'Active', N'Inactive', N'Suspended', N'Deleted', N'Pending', N'Rejected')");
        });
        b.Property(x => x.Email).HasMaxLength(255);
        b.HasIndex(x => x.Email).IsUnique();
        b.Property(x => x.PasswordHash).HasMaxLength(255);
        b.Property(x => x.FullName).HasMaxLength(150);
        b.Property(x => x.DisplayName).HasMaxLength(100);
        b.Property(x => x.PhoneNumber).HasMaxLength(30);
        b.Property(x => x.ProfilePhotoUrl).HasMaxLength(500);
        b.Property(x => x.Role).HasMaxLength(20);
        b.Property(x => x.Status).HasMaxLength(20).HasDefaultValue("Active");
        b.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
    }
}
