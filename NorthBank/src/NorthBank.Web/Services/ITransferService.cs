using NorthBank.Web.DTOs;

namespace NorthBank.Web.Services;

public interface ITransferService
{
    Task<List<AccountDto>> GetAccountsAsync(int customerId);
    Task<List<TransactionDto>> GetHistoryAsync(int customerId, int count = 50);
    Task<TransferPageDto> GetTransferPageAsync(int customerId, TransferDto? form = null);   // form = what was typed, after a refusal
    Task<string?> SendAsync(int customerId, TransferDto dto);   // null = sent, otherwise why it was refused
}
