using Microsoft.EntityFrameworkCore;
using NorthBank.Web.Models;

namespace NorthBank.Web.Tests;

public class MigrationTests(DbFixture fixture) : IClassFixture<DbFixture>
{
    [Fact]
    public async Task Migrations_create_the_Rules_model()
    {
        await using var db = fixture.NewContext();
        var model = await db.FraudModels.SingleAsync(m => m.ModelId == 1);
        Assert.Equal("Rules", model.Name);
        Assert.Equal("Classifier", model.ModelKind);
    }

    [Theory]
    [InlineData("Refund", true)]
    [InlineData("Bogus", false)]
    public async Task Database_checks_the_transaction_type(string type, bool allowed)
    {
        var account = await fixture.SeedCustomerAsync();
        await using var db = fixture.NewContext();
        db.Transactions.Add(new Transaction
        {
            TransactionRef = $"T-{type}", AccountId = account.AccountId, Direction = "Credit",
            TransactionType = type, Amount = 1m, CreatedAt = DateTime.UtcNow,
        });

        var error = await Record.ExceptionAsync(() => db.SaveChangesAsync());

        Assert.Equal(allowed, error is null);
    }
}
