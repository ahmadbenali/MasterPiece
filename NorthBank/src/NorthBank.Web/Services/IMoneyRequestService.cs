using NorthBank.Web.DTOs;

namespace NorthBank.Web.Services;

public interface IMoneyRequestService
{
    Task<MoneyRequestsPageDto> GetPageAsync(int customerId, MoneyRequestFormDto? form = null);   // form = what was typed, after a refusal
    // null = it worked, otherwise the reason
    Task<string?> CreateAsync(int requesterId, MoneyRequestFormDto dto);
    Task<string?> DeclineAsync(int payerId, int requestId);
    Task<string?> CancelAsync(int requesterId, int requestId);
    Task<SendResult> AcceptAsync(int payerId, int requestId, string? pin);   // pays through TransferService
}
