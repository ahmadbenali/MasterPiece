using NorthBank.Web.Models;

namespace NorthBank.Web.DTOs;

// everything the transfer page shows: the customer's account, the form, the history, the categories to choose from,
// and the category this customer used last time for each recipient account
public record TransferPageDto(AccountDto? Account, TransferDto Form, List<TransactionDto> History,
    List<SpendingCategory> Categories, Dictionary<string, int> LastCategories);
