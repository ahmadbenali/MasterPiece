namespace NorthBank.Web.DTOs;

// the numbers on the admin overview; days are UTC days
public record OverviewDto(
    IReadOnlyList<int> PerDay,        // money movements on each of the last 7 days; the last one is today
    int Completed, int OnHold, int Blocked,
    int High, int Medium,             // flagged transfers by rule level
    int ApprovedToday, int RejectedToday,
    HeldTransferDto? Next,            // the held transfer with the highest rule score
    DateTime? OldestHeldAt,
    IReadOnlyList<StreamRowDto> Recent);
