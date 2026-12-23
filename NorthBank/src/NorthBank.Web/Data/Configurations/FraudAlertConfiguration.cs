using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NorthBank.Web.Models;

namespace NorthBank.Web.Data.Configurations;

public class FraudAlertConfiguration : IEntityTypeConfiguration<FraudAlert>
{
    public void Configure(EntityTypeBuilder<FraudAlert> b)
    {
        b.ToTable("FraudAlerts", t =>
        {
            t.HasCheckConstraint("CK_FraudAlerts_Level", "[RiskLevel] IN (N'Low', N'Medium', N'High', N'Critical')");
            t.HasCheckConstraint("CK_FraudAlerts_Status",
                "[Status] IN (N'Pending', N'InReview', N'Cleared', N'Confirmed', N'FalsePositive')");
        });
        b.HasKey(x => x.AlertId);
        b.Property(x => x.RiskLevel).HasMaxLength(10);
        b.Property(x => x.Indicators).HasMaxLength(255);
        b.Property(x => x.Status).HasMaxLength(20).HasDefaultValue("Pending");
        b.Property(x => x.FlaggedAt).HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasIndex(x => x.TransactionId).IsUnique();   // one alert per transfer
        b.HasOne<Transaction>().WithOne().HasForeignKey<FraudAlert>(x => x.TransactionId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.AssignedTo).OnDelete(DeleteBehavior.NoAction);
    }
}
