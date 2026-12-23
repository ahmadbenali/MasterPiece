using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NorthBank.Web.Models;

namespace NorthBank.Web.Data.Configurations;

public class CaseFileConfiguration : IEntityTypeConfiguration<CaseFile>
{
    public void Configure(EntityTypeBuilder<CaseFile> b)
    {
        b.ToTable("CaseFiles");
        b.HasKey(x => x.CaseNoteId);
        b.Property(x => x.CaseNoteId).ValueGeneratedNever();   // same value as CaseNotes.CaseNoteId
        b.Property(x => x.FileName).HasMaxLength(150);
        b.Property(x => x.ContentType).HasMaxLength(50);
        b.HasOne<CaseNote>().WithOne(n => n.File).HasForeignKey<CaseFile>(x => x.CaseNoteId).OnDelete(DeleteBehavior.NoAction);
    }
}
