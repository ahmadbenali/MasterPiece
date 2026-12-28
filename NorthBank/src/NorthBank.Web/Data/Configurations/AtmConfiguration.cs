using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NorthBank.Web.Models;

namespace NorthBank.Web.Data.Configurations;

public class AtmConfiguration : IEntityTypeConfiguration<Atm>
{
    public void Configure(EntityTypeBuilder<Atm> b)
    {
        b.ToTable("Atms", t => t.HasCheckConstraint("CK_Atms_Hours",
            "([OpensAt] IS NULL AND [ClosesAt] IS NULL) OR ([OpensAt] IS NOT NULL AND [ClosesAt] IS NOT NULL AND [OpensAt] < [ClosesAt])"));
        b.Property(x => x.Name).HasMaxLength(100);
        b.Property(x => x.City).HasMaxLength(100);
        b.Property(x => x.Area).HasMaxLength(100);
        // demo locations: real places in Jordan, but no NorthBank machine stands there.
        // Managers edit the rows on /manager/atms. A change here becomes a migration that overwrites their edit.
        b.HasData(
            new Atm { AtmId = 1, Name = "Central branch", City = "Amman", Area = "Downtown", Latitude = 31.951600m, Longitude = 35.934000m, IsBranch = true, OpensAt = new TimeOnly(8, 30), ClosesAt = new TimeOnly(15, 0), ClosedOnWeekend = true },
            new Atm { AtmId = 2, Name = "Abdali Boulevard", City = "Amman", Area = "Abdali", Latitude = 31.963700m, Longitude = 35.906600m },
            new Atm { AtmId = 3, Name = "Sweifieh branch", City = "Amman", Area = "Sweifieh", Latitude = 31.958300m, Longitude = 35.861400m, IsBranch = true, OpensAt = new TimeOnly(8, 30), ClosesAt = new TimeOnly(15, 0), ClosedOnWeekend = true },
            new Atm { AtmId = 4, Name = "Queen Alia Airport", City = "Amman", Area = "Airport", Latitude = 31.722600m, Longitude = 35.993200m },
            new Atm { AtmId = 5, Name = "University branch", City = "Irbid", Area = "University area", Latitude = 32.536600m, Longitude = 35.855300m, IsBranch = true, OpensAt = new TimeOnly(8, 30), ClosesAt = new TimeOnly(15, 0), ClosedOnWeekend = true },
            new Atm { AtmId = 6, Name = "Zarqa city centre", City = "Zarqa", Area = "City centre", Latitude = 32.072800m, Longitude = 36.088000m, OpensAt = new TimeOnly(10, 0), ClosesAt = new TimeOnly(22, 0) },
            new Atm { AtmId = 7, Name = "Salt city centre", City = "Salt", Area = "City centre", Latitude = 32.039200m, Longitude = 35.727200m, OpensAt = new TimeOnly(10, 0), ClosesAt = new TimeOnly(22, 0) },
            new Atm { AtmId = 8, Name = "Aqaba beach road", City = "Aqaba", Area = "City centre", Latitude = 29.532000m, Longitude = 35.006300m });
    }
}
