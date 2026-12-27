using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NorthBank.Web.Models;

namespace NorthBank.Web.Data.Configurations;

public class MoneyRequestConfiguration : IEntityTypeConfiguration<MoneyRequest>
{
    public void Configure(EntityTypeBuilder<MoneyRequest> b)
    {
        b.ToTable("MoneyRequests", t =>
        {
            t.HasCheckConstraint("CK_MoneyRequests_Amount", "[Amount] > 0");
            t.HasCheckConstraint("CK_MoneyRequests_Status", "[Status] IN (N'Pending', N'Accepted', N'Declined', N'Cancelled')");
            t.HasCheckConstraint("CK_MoneyRequests_TwoPeople", "[RequesterId] <> [PayerId]");
        });
        b.Property(x => x.Status).HasMaxLength(20);
        b.Property(x => x.TransactionRef).HasMaxLength(20);
        b.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
        // one waiting request to the same person at a time: stops a double click and a flood of messages
        b.HasIndex(x => new { x.RequesterId, x.PayerId }).IsUnique().HasFilter("[Status] = N'Pending'")
            .HasDatabaseName("UX_MoneyRequests_OneWaiting");
        b.HasIndex(x => x.PayerId);
        b.HasIndex(x => x.TransactionRef).IsUnique();
        b.HasOne<Customer>().WithMany().HasForeignKey(x => x.RequesterId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<Customer>().WithMany().HasForeignKey(x => x.PayerId).OnDelete(DeleteBehavior.NoAction);
    }
}
