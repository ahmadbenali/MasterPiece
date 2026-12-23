using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NorthBank.Web.Models;

namespace NorthBank.Web.Data.Configurations;

public class FraudAssessmentConfiguration : IEntityTypeConfiguration<FraudAssessment>
{
    public void Configure(EntityTypeBuilder<FraudAssessment> b)
    {
        b.ToTable("FraudAssessments", t =>
        {
            t.HasCheckConstraint("CK_FraudAssessments_Risk", "[RiskScore] BETWEEN 0 AND 1");
            t.HasCheckConstraint("CK_FraudAssessments_Level", "[RiskLevel] IN (N'Low', N'Medium', N'High', N'Critical')");
        });
        b.HasKey(x => x.AssessmentId);
        b.Property(x => x.RiskLevel).HasMaxLength(10);
        b.Property(x => x.Recommendation).HasMaxLength(500);
        b.Property(x => x.Features).HasMaxLength(600);
        b.Property(x => x.AssessedAt).HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasIndex(x => new { x.TransactionId, x.ModelId }).IsUnique().HasDatabaseName("UQ_FraudAssessments");
        b.HasOne<Transaction>().WithMany().HasForeignKey(x => x.TransactionId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<FraudModel>().WithMany().HasForeignKey(x => x.ModelId).OnDelete(DeleteBehavior.NoAction);
        b.HasMany(x => x.Factors).WithOne().HasForeignKey(f => f.AssessmentId).OnDelete(DeleteBehavior.Cascade);
    }
}
