namespace NorthBank.Web.DTOs;

// what a customer can send today (UTC); null = no limit. SentToday counts transfers on hold too.
public record TransferLimitsDto(decimal? Daily, decimal? PerTransfer, decimal SentToday)
{
    public decimal? LeftToday => Daily is decimal limit ? Math.Max(0, limit - SentToday) : null;
}
