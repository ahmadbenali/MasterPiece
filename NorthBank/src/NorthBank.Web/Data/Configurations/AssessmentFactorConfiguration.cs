using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NorthBank.Web.Models;

namespace NorthBank.Web.Data.Configurations;

public class AssessmentFactorConfiguration : IEntityTypeConfiguration<AssessmentFactor>
{
    public void Configure(EntityTypeBuilder<AssessmentFactor> b)
    {
        b.ToTable("AssessmentFactors");
        b.HasKey(x => x.FactorId);
        b.Property(x => x.FactorName).HasMaxLength(100);
    }
}
