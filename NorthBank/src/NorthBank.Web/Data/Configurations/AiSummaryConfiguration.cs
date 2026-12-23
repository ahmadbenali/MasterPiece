using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NorthBank.Web.Models;

namespace NorthBank.Web.Data.Configurations;

public class AiSummaryConfiguration : IEntityTypeConfiguration<AiSummary>
{
    public void Configure(EntityTypeBuilder<AiSummary> b)
    {
        b.ToTable("AiSummaries");
        b.HasKey(x => x.TransactionId);                        // one summary per transfer
        b.Property(x => x.TransactionId).ValueGeneratedNever();
        b.Property(x => x.Text).HasMaxLength(AiSummary.MaxLength);
        b.Property(x => x.Model).HasMaxLength(100);
        b.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasOne<Transaction>().WithOne().HasForeignKey<AiSummary>(x => x.TransactionId).OnDelete(DeleteBehavior.NoAction);
    }
}
