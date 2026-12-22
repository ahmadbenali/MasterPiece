using System.ComponentModel.DataAnnotations;

namespace NorthBank.Web.DTOs;

// what the customer's Security page shows
public record SecurityPageDto(List<ActiveSessionDto> Active, List<RecentLoginDto> Recent, decimal BankLimit, decimal DailyLimit, decimal PerTransferLimit);

public record ActiveSessionDto(long SessionId, string? DeviceName, DateTime StartedAt, DateTime LastSeenAt, bool IsCurrent);

public record RecentLoginDto(DateTime At, string? DeviceName, bool IsSuccessful);

public class TransferLimitsFormDto
{
    public decimal DailyLimit { get; set; }
    public decimal PerTransferLimit { get; set; }

    [Required(ErrorMessage = "Enter your current password.")]
    public string CurrentPassword { get; set; } = "";
}
