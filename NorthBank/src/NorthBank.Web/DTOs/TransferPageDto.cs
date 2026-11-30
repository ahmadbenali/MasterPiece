namespace NorthBank.Web.DTOs;

// everything the transfer page shows: the customer's account, the form, and the history
public record TransferPageDto(AccountDto? Account, TransferDto Form, List<TransactionDto> History);
