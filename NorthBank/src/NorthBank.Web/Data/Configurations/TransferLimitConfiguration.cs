using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NorthBank.Web.Models;

namespace NorthBank.Web.Data.Configurations;

public class TransferLimitConfiguration : IEntityTypeConfiguration<TransferLimit>
{
    public void Configure(EntityTypeBuilder<TransferLimit> b)
    {
        b.ToTable("TransferLimits", t => t.HasCheckConstraint("CK_TransferLimits", "[PerTransferLimit] > 0 AND [PerTransferLimit] <= [DailyLimit]"));
        b.HasKey(x => x.CustomerId);
        b.Property(x => x.CustomerId).ValueGeneratedNever();   // same value as Customers.CustomerId
        b.HasOne<Customer>().WithOne().HasForeignKey<TransferLimit>(x => x.CustomerId).OnDelete(DeleteBehavior.NoAction);
    }
}
