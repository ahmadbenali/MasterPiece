using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NorthBank.Web.Models;

namespace NorthBank.Web.Data.Configurations;

public class SavingsPotConfiguration : IEntityTypeConfiguration<SavingsPot>
{
    public void Configure(EntityTypeBuilder<SavingsPot> b)
    {
        b.ToTable("SavingsPots", t =>
        {
            t.HasCheckConstraint("CK_SavingsPots_Goal", "[GoalAmount] > 0");
            t.HasCheckConstraint("CK_SavingsPots_Balance", "[Balance] >= 0");
            t.HasCheckConstraint("CK_SavingsPots_Status", "[Status] IN (N'Open', N'Closed')");
            t.HasCheckConstraint("CK_SavingsPots_ClosedIsEmpty", "[Status] = N'Open' OR [Balance] = 0");   // no money is left behind in a deleted pot
        });
        b.HasKey(x => x.PotId);
        b.Property(x => x.Name).HasMaxLength(50);
        b.Property(x => x.Status).HasMaxLength(20);
        b.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
        // one open pot per name: a double click on Create cannot make the same pot twice
        b.HasIndex(x => new { x.CustomerId, x.Name }).IsUnique().HasFilter("[Status] = N'Open'")
            .HasDatabaseName("UX_SavingsPots_OpenName");
        b.HasOne<Customer>().WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.NoAction);
    }
}
