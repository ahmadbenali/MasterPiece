using Microsoft.EntityFrameworkCore;

namespace NorthBank.Web.Models;

// a cash machine, or a branch that has one
public class Atm
{
    public int AtmId { get; set; }
    public string Name { get; set; } = "";
    public string City { get; set; } = "";
    public string Area { get; set; } = "";
    [Precision(9, 6)]
    public decimal Latitude { get; set; }
    [Precision(9, 6)]
    public decimal Longitude { get; set; }
    public bool IsBranch { get; set; }
    public TimeOnly? OpensAt { get; set; }        // both null = open 24 hours
    public TimeOnly? ClosesAt { get; set; }
    public bool ClosedOnWeekend { get; set; }     // Friday and Saturday

    public bool IsOpen(DateTime jordanTime)
    {
        if (ClosedOnWeekend && jordanTime.DayOfWeek is (DayOfWeek.Friday or DayOfWeek.Saturday)) return false;
        if (OpensAt is null || ClosesAt is null) return true;
        var time = TimeOnly.FromDateTime(jordanTime);
        return time >= OpensAt && time < ClosesAt;
    }
}
