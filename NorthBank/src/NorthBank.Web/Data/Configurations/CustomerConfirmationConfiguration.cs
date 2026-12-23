using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NorthBank.Web.Models;

namespace NorthBank.Web.Data.Configurations;

public class CustomerConfirmationConfiguration : IEntityTypeConfiguration<CustomerConfirmation>
{
    public void Configure(EntityTypeBuilder<CustomerConfirmation> b)
    {
        b.ToTable("CustomerConfirmations", t => t.HasCheckConstraint("CK_CustomerConfirmations_Response",
            "[Response] IN (N'Recognized', N'NotRecognized')"));
        b.HasKey(x => x.ConfirmationId);
        b.Property(x => x.Response).HasMaxLength(20);
        b.Property(x => x.RespondedAt).HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasIndex(x => x.TransactionId).IsUnique();   // one answer per transfer
        b.HasOne<Transaction>().WithOne().HasForeignKey<CustomerConfirmation>(x => x.TransactionId).OnDelete(DeleteBehavior.NoAction);
    }
}
