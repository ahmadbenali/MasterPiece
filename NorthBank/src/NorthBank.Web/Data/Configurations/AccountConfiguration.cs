using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NorthBank.Web.Models;

namespace NorthBank.Web.Data.Configurations;

public class AccountConfiguration : IEntityTypeConfiguration<Account>
{
    public void Configure(EntityTypeBuilder<Account> b)
    {
        b.ToTable("Accounts", t =>
        {
            t.HasCheckConstraint("CK_Accounts_Type", "[AccountType] IN (N'Checking', N'Savings', N'Company')");
            t.HasCheckConstraint("CK_Accounts_Status", "[Status] IN (N'Active', N'Inactive', N'Suspended', N'Frozen', N'Closed')");
        });
        b.Property(x => x.AccountNumber).HasMaxLength(34);
        b.HasIndex(x => x.AccountNumber).IsUnique();
        b.HasIndex(x => x.CustomerId).IsUnique().HasDatabaseName("UX_Accounts_OneCustomer");   // one account per customer (decision 003)
        b.Property(x => x.AccountType).HasMaxLength(20);
        b.Property(x => x.Balance).HasDefaultValue(0m);
        b.Property(x => x.Status).HasMaxLength(20).HasDefaultValue("Active");
        b.Property(x => x.OpenedAt).HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasOne<Customer>().WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.NoAction);
    }
}
