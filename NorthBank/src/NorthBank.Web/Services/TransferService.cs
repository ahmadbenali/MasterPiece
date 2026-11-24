using Microsoft.EntityFrameworkCore;
using NorthBank.Web.Data;
using NorthBank.Web.DTOs;

namespace NorthBank.Web.Services;

public class TransferService(NorthBankDbContext db) : ITransferService
{
    public Task<List<AccountDto>> GetAccountsAsync(int customerId) =>
        db.Accounts
            .Where(a => a.CustomerId == customerId)   // only this customer's accounts
            .OrderBy(a => a.AccountNumber)
            .Select(a => new AccountDto(a.AccountId, a.AccountNumber, a.AccountType, a.Status,
                a.Balance, a.DailyWireLimit))
            .ToListAsync();
}
