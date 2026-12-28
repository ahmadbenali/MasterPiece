namespace NorthBank.Web.DTOs;

// what the manager typed in the filter of the Audit log page; it comes from the address (?staffId=2&from=2026-12-01)
public class AuditFilterDto
{
    public int? StaffId { get; set; }
    public string? Action { get; set; }     // e.g. "SuspendCustomer"
    public DateOnly? From { get; set; }     // UTC days, both included
    public DateOnly? To { get; set; }
    public int PageNumber { get; set; } = 1;

    public bool IsEmpty => StaffId is null && string.IsNullOrEmpty(Action) && From is null && To is null;
}

// one page of the audit log; Total counts every match, not only the ones on this page
public record AuditPageDto(IReadOnlyList<AuditRowDto> Items, int Total, int PageNumber, int PageCount, AuditFilterDto Filter,
    IReadOnlyList<AuditStaffDto> Staff, IReadOnlyList<string> Actions);   // the choices of the two lists

// Url = the page about the thing it was done to; null = there is none
public record AuditRowDto(DateTime At, string Staff, string Role, string Action, string On, string? Url, string? Details);

public record AuditStaffDto(int UserId, string FullName, string Status);
