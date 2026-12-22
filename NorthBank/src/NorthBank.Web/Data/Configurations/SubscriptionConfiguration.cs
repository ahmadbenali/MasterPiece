using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NorthBank.Web.Models;

namespace NorthBank.Web.Data.Configurations;

public class SubscriptionConfiguration : IEntityTypeConfiguration<Subscription>
{
    public void Configure(EntityTypeBuilder<Subscription> b)
    {
        b.ToTable("Subscriptions", t =>
        {
            t.HasCheckConstraint("CK_Subscriptions_Amount", "[Amount] > 0");
            t.HasCheckConstraint("CK_Subscriptions_Status", "[Status] IN (N'Active', N'Paused', N'Cancelled')");
        });
        b.Property(x => x.Status).HasMaxLength(20);
        b.Property(x => x.LastResult).HasMaxLength(300);
        b.Property(x => x.PaymentKey).HasMaxLength(8);
        b.HasIndex(x => x.PaymentKey).IsUnique();
        b.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
        // the same plan only once at a time; after a cancel the customer may subscribe again
        b.HasIndex(x => new { x.CustomerId, x.PlanId }).IsUnique().HasFilter("[Status] <> N'Cancelled'")
            .HasDatabaseName("UX_Subscriptions_OnePerPlan");
        b.HasOne<Customer>().WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<SubscriptionPlan>().WithMany().HasForeignKey(x => x.PlanId).OnDelete(DeleteBehavior.NoAction);
    }
}
