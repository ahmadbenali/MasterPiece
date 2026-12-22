using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NorthBank.Web.Models;

namespace NorthBank.Web.Data.Configurations;

public class CardConfiguration : IEntityTypeConfiguration<Card>
{
    public void Configure(EntityTypeBuilder<Card> b)
    {
        b.ToTable("Cards", t =>
        {
            t.HasCheckConstraint("CK_Cards_Status", "[Status] IN (N'Active', N'Frozen')");
            t.HasCheckConstraint("CK_Cards_Limit", "[DailySpendingLimit] > 0");
        });
        b.Property(x => x.Last4).HasMaxLength(4);
        b.Property(x => x.Status).HasMaxLength(20);
        b.HasIndex(x => x.AccountId).IsUnique();   // one card per account
        b.HasOne<Account>().WithOne().HasForeignKey<Card>(x => x.AccountId).OnDelete(DeleteBehavior.NoAction);
    }
}
