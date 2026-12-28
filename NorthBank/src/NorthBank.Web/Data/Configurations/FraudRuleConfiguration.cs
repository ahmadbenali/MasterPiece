using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NorthBank.Web.Models;

namespace NorthBank.Web.Data.Configurations;

public class FraudRuleConfiguration : IEntityTypeConfiguration<FraudRule>
{
    public void Configure(EntityTypeBuilder<FraudRule> b)
    {
        // the database refuses bad limits too, even if someone changes them with SQL
        b.ToTable("FraudRules", t =>
        {
            t.HasCheckConstraint("CK_FraudRules_HoldScore", "[HoldScore] > 0.40 AND [HoldScore] <= 1");
            t.HasCheckConstraint("CK_FraudRules_LargeAmount", "[LargeAmount] >= 1");
            t.HasCheckConstraint("CK_FraudRules_FastTransfers", "[FastTransfers] >= 2");
            t.HasCheckConstraint("CK_FraudRules_ManagerAmount", "[ManagerAmount] >= 1");
            t.HasCheckConstraint("CK_FraudRules_ManagerScore", "[ManagerScore] > 0.40 AND [ManagerScore] <= 1");
        });
        b.HasKey(x => x.RuleId);
        b.Property(x => x.RuleId).ValueGeneratedNever();
        b.Property(x => x.HoldScore).HasPrecision(4, 3);
        b.Property(x => x.LargeAmount).HasPrecision(18, 2);
        b.Property(x => x.ManagerAmount).HasPrecision(18, 2);
        b.Property(x => x.ManagerScore).HasPrecision(4, 3);
        b.Property(x => x.Version).IsConcurrencyToken();
        b.HasData(new FraudRule());
    }
}
