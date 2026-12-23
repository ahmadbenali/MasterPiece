using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NorthBank.Web.Models;

namespace NorthBank.Web.Data.Configurations;

public class CaseNoteConfiguration : IEntityTypeConfiguration<CaseNote>
{
    public void Configure(EntityTypeBuilder<CaseNote> b)
    {
        b.ToTable("CaseNotes");
        b.Property(x => x.Text).HasMaxLength(CaseNote.MaxLength);
        b.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasIndex(x => x.AlertId).HasFilter("[IsDecision] = 1").IsUnique().HasDatabaseName("UX_CaseNotes_OneDecision");   // a case is decided once
        b.HasIndex(x => new { x.AlertId, x.CaseNoteId }).HasDatabaseName("IX_CaseNotes_Alert");
        b.HasOne<FraudAlert>().WithMany().HasForeignKey(x => x.AlertId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction);
    }
}
