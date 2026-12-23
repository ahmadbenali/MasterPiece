using NorthBank.Web.Models;

namespace NorthBank.Web.DTOs;

// what the customer typed above the list; it comes from the address, e.g. ?direction=in&search=rent&pageNumber=2
public class HistoryFilterDto
{
    public string? Direction { get; set; }   // "in", "out", or anything else = all
    public string? Search { get; set; }      // part of the description or the reference
    public int PageNumber { get; set; } = 1;
}

// one page of the History page; Total counts every match, not only the ones on this page
public record HistoryPageDto(AccountDto? Account, List<TransactionDto> Items, int Total, int PageNumber, int PageCount, HistoryFilterDto Filter,
    List<SpendingCategory> Categories);
