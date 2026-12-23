using NorthBank.Web.DTOs;

namespace NorthBank.Web.Services;

public interface ITransferService
{
    Task<List<AccountDto>> GetAccountsAsync(int customerId);
    Task<List<TransactionDto>> GetHistoryAsync(int customerId, int count = 50);
    Task<HistoryPageDto> GetHistoryPageAsync(int customerId, HistoryFilterDto filter);   // every transaction, 25 on a page
    Task<TransferPageDto> GetTransferPageAsync(int customerId, TransferDto? form = null);   // form = what was typed, after a refusal
    Task SetFavoriteAsync(int customerId, string? destination, bool favorite);   // only someone this customer already sent money to
    Task<SendResult> SendAsync(int customerId, TransferDto dto);   // Sent, Held (under review) or Refused (with the reason)
}
