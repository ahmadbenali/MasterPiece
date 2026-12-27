using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NorthBank.Web.Models;

namespace NorthBank.Web.Data.Configurations;

public class TransactionConfiguration : IEntityTypeConfiguration<Transaction>
{
    public void Configure(EntityTypeBuilder<Transaction> b)
    {
        b.ToTable("Transactions", t =>
        {
            t.HasCheckConstraint("CK_Transactions_Direction", "[Direction] IN (N'Debit', N'Credit')");
            t.HasCheckConstraint("CK_Transactions_Type",
                "[TransactionType] IN (N'Transfer', N'CardPayment', N'Deposit', N'Salary', N'Withdrawal', N'Subscription', N'Fee', N'Interest', N'Refund', N'PotIn', N'PotOut')");
            t.HasCheckConstraint("CK_Transactions_Rail",
                "[Rail] IN (N'Internal', N'SWIFT', N'RTP', N'ACH', N'FedWire', N'POS', N'ATM')");
            t.HasCheckConstraint("CK_Transactions_Amount", "[Amount] > 0");
            t.HasCheckConstraint("CK_Transactions_Status",
                "[Status] IN (N'Pending', N'Completed', N'OnHold', N'Blocked', N'Cancelled', N'Failed')");
        });
        b.Property(x => x.TransactionRef).HasMaxLength(20);
        b.HasIndex(x => x.TransactionRef).IsUnique();   // the double-click guard in TransferService
        b.Property(x => x.Direction).HasMaxLength(6);
        b.Property(x => x.TransactionType).HasMaxLength(20);
        b.Property(x => x.Rail).HasMaxLength(20);
        b.Property(x => x.Description).HasMaxLength(255);
        b.Property(x => x.CounterpartyName).HasMaxLength(150);
        b.Property(x => x.Status).HasMaxLength(20).HasDefaultValue("Pending");
        b.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasIndex(x => new { x.AccountId, x.CreatedAt }).IsDescending(false, true)
            .HasDatabaseName("IX_Transactions_Account_Date");
        b.HasOne<Account>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<Account>().WithMany().HasForeignKey(x => x.CounterAccountId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<SpendingCategory>().WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<SavingsPot>().WithMany().HasForeignKey(x => x.PotId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<Beneficiary>().WithMany().HasForeignKey(x => x.BeneficiaryId).OnDelete(DeleteBehavior.NoAction);
    }
}
