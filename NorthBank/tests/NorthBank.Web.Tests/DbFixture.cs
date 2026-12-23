using Microsoft.EntityFrameworkCore;
using NorthBank.Web.Data;
using NorthBank.Web.Models;

namespace NorthBank.Web.Tests;

// a real, empty SQL Server database for the tests; deleted when the tests finish. Never the NorthBank database.
public class DbFixture : IAsyncLifetime
{
    private readonly string connectionString =
        $"Server=localhost;Database=NorthBank_test_{Guid.NewGuid():N};Trusted_Connection=True;TrustServerCertificate=True";

    public NorthBankDbContext NewContext() => new(
        new DbContextOptionsBuilder<NorthBankDbContext>().UseSqlServer(connectionString).Options);

    public async Task InitializeAsync()
    {
        await using var db = NewContext();
        await db.Database.MigrateAsync();   // build the tables with the real migrations
    }

    public async Task DisposeAsync()
    {
        await using var db = NewContext();
        await db.Database.EnsureDeletedAsync();
    }

    // one customer with one account, for any test that needs money
    public async Task<Account> SeedCustomerAsync(decimal balance = 1000m)
    {
        await using var db = NewContext();
        var user = new User
        {
            Email = $"{Guid.NewGuid():N}@test.local", PasswordHash = "x", FullName = "Test Person",
            Role = "Customer", CreatedAt = DateTime.UtcNow,
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();

        db.Customers.Add(new Customer { CustomerId = user.UserId, CustomerNumber = $"T-{user.UserId}" });
        var account = Account.Open(user.UserId, "Checking", balance);
        db.Accounts.Add(account);
        await db.SaveChangesAsync();
        return account;
    }
}
