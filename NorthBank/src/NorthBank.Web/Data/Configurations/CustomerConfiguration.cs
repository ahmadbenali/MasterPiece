using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NorthBank.Web.Models;

namespace NorthBank.Web.Data.Configurations;

public class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> b)
    {
        b.Property(x => x.CustomerNumber).HasMaxLength(20);
        b.Property(x => x.PinHash).HasMaxLength(255);
        b.HasIndex(x => x.CustomerNumber).IsUnique();
        // CustomerId is both the primary key and a foreign key to Users
        b.HasOne<User>().WithOne().HasForeignKey<Customer>(x => x.CustomerId).OnDelete(DeleteBehavior.NoAction);
    }
}
