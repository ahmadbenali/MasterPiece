using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NorthBank.Web.Models;

namespace NorthBank.Web.Data.Configurations;

public class UserPhotoConfiguration : IEntityTypeConfiguration<UserPhoto>
{
    public void Configure(EntityTypeBuilder<UserPhoto> b)
    {
        b.ToTable("UserPhotos");
        b.HasKey(x => x.UserId);
        b.Property(x => x.UserId).ValueGeneratedNever();   // same value as Users.UserId
        b.HasOne<User>().WithOne().HasForeignKey<UserPhoto>(x => x.UserId).OnDelete(DeleteBehavior.NoAction);
    }
}
