using NorthBank.Web.DTOs;

namespace NorthBank.Web.Services;

public interface ICashDeskService
{
    Task<CashDeskPageDto> GetAsync(CashFormDto? form = null);   // form = what was typed, after a refusal
    Task<string?> RecordAsync(CashFormDto dto, int staffUserId);   // null = done, otherwise why not
}
