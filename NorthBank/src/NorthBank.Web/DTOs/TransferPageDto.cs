using NorthBank.Web.Models;

namespace NorthBank.Web.DTOs;

// everything the transfer page shows: the customer's account, the form, the history, the categories to choose from,
// the category this customer used last time for each recipient account, and the people they already sent money to
public record TransferPageDto(AccountDto? Account, TransferDto Form, List<TransactionDto> History,
    List<SpendingCategory> Categories, Dictionary<string, int> LastCategories, List<RecipientDto> Recipients);

public record RecipientDto(string Name, string Bank, string Destination, bool IsFavorite);
