using Microsoft.EntityFrameworkCore;
using NorthBank.Web.Models;

namespace NorthBank.Web.Data;

public class NorthBankDbContext(DbContextOptions<NorthBankDbContext> options) : DbContext(options)
{
    //DbSet properties represent the tables in the database. Each DbSet corresponds to a table, and each entity class corresponds to a row in that table.
    public DbSet<User> Users => Set<User>();
    public DbSet<LoginSession> LoginSessions => Set<LoginSession>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<Transaction> Transactions => Set<Transaction>();
    public DbSet<Beneficiary> Beneficiaries => Set<Beneficiary>();



    //To connect to the database, we need to override the OnConfiguring method and provide the connection string.
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(NorthBankDbContext).Assembly);
    }
}
