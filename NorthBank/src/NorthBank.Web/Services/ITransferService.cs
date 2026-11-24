using NorthBank.Web.DTOs;

namespace NorthBank.Web.Services;

public interface ITransferService
{
    Task<List<AccountDto>> GetAccountsAsync(int customerId);
}
