namespace NorthBank.Web.DTOs;

// the Reports page. Staff decide what a held transfer was: Reject = fraud, Approve = false alarm
public record ReportDto(
    int Scored, int Flagged,                       // sent transfers the rules scored; Medium and High ones
    int Fraud, int FalseAlarms, int Waiting,       // held transfers only
    IReadOnlyList<ReportWeekDto> Weeks,            // the last 4 weeks, oldest first; the last one ends today
    IReadOnlyList<ReportModelDto> Models,
    IReadOnlyList<StaffActionDto> Actions);        // the newest 20

public record ReportWeekDto(DateTime From, DateTime To, int Flagged, int Fraud, int FalseAlarms);

// Agreed: the model said Medium or more and staff rejected, or it said Low and staff approved
public record ReportModelDto(string Name, int Scored, int Flagged, int Decided, int Agreed);

public record StaffActionDto(DateTime At, string Staff, string Action, string EntityType, string EntityId);
