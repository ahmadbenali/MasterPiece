using Microsoft.EntityFrameworkCore;

namespace NorthBank.Web.Data;

public class NorthBankDbContext(DbContextOptions<NorthBankDbContext> options) : DbContext(options)
{
    // DbSet<T> properties for the entities in Models go here.

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(NorthBankDbContext).Assembly);
    }
}
