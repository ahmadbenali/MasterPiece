namespace NorthBank.Web.DTOs;

// one new customer on the admin "New customers" page; RejectionReason = null while they wait
public record ApplicationDto(int CustomerId, string FullName, string? Nickname, string Email, string? Phone, DateOnly? DateOfBirth,
    string? NationalId, string? Address, string? City, string? AccountType, string? Occupation, string? Employer,
    decimal? MonthlyIncome, DateTime CreatedAt, string Status, string? RejectionReason);
