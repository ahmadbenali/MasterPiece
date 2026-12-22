using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NorthBank.Web.Models;

namespace NorthBank.Web.Data.Configurations;

public class SpendingCategoryConfiguration : IEntityTypeConfiguration<SpendingCategory>
{
    public void Configure(EntityTypeBuilder<SpendingCategory> b)
    {
        b.ToTable("SpendingCategories");
        b.HasKey(x => x.CategoryId);
        b.Property(x => x.Name).HasMaxLength(50);
        b.HasIndex(x => x.Name).IsUnique();
        b.HasData(
            new SpendingCategory { CategoryId = 1, Name = "Shopping" },
            new SpendingCategory { CategoryId = 2, Name = "Groceries" },
            new SpendingCategory { CategoryId = 3, Name = "Transport" },
            new SpendingCategory { CategoryId = 4, Name = "Dining" },
            new SpendingCategory { CategoryId = 5, Name = "Bills" },
            new SpendingCategory { CategoryId = 6, Name = "Subscriptions" },
            new SpendingCategory { CategoryId = 7, Name = "Other" },
            new SpendingCategory { CategoryId = 8, Name = "Friends & family" });
    }
}
