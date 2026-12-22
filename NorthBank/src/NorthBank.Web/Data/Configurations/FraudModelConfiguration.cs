using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NorthBank.Web.Models;

namespace NorthBank.Web.Data.Configurations;

public class FraudModelConfiguration : IEntityTypeConfiguration<FraudModel>
{
    public void Configure(EntityTypeBuilder<FraudModel> b)
    {
        b.ToTable("FraudModels", t => t.HasCheckConstraint("CK_FraudModels_Kind", "[ModelKind] IN (N'Classifier', N'LLM')"));
        b.HasKey(x => x.ModelId);
        b.Property(x => x.Name).HasMaxLength(50);
        b.Property(x => x.Version).HasMaxLength(20);
        b.Property(x => x.ModelKind).HasMaxLength(20);
        b.Property(x => x.Provider).HasMaxLength(50);
        b.Property(x => x.IsActive).HasDefaultValue(true);
        b.HasIndex(x => new { x.Name, x.Version }).IsUnique().HasDatabaseName("UQ_FraudModels");
        // the rule score needs a "model" row to point at; 2..4 are the three Groq LLMs (names must match appsettings "Llm:Models")
        b.HasData(
            new FraudModel { ModelId = 1, Name = "Rules", Version = "1", ModelKind = "Classifier", Provider = "NorthBank", IsActive = true },
            new FraudModel { ModelId = 2, Name = "allam-2-7b", Version = "1", ModelKind = "LLM", Provider = "Groq", IsActive = true },
            new FraudModel { ModelId = 3, Name = "openai/gpt-oss-120b", Version = "1", ModelKind = "LLM", Provider = "Groq", IsActive = true },
            new FraudModel { ModelId = 4, Name = "qwen/qwen3.8-27b", Version = "1", ModelKind = "LLM", Provider = "Groq", IsActive = true });
    }
}
