using Microsoft.EntityFrameworkCore;
using NorthBank.Web.Models;

namespace NorthBank.Web.Data;

public class NorthBankDbContext(DbContextOptions<NorthBankDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(NorthBankDbContext).Assembly);
    }
}
