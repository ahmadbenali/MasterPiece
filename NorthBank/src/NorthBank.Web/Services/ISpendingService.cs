using NorthBank.Web.DTOs;

namespace NorthBank.Web.Services;

public interface ISpendingService
{
    Task<InsightsDto> GetInsightsAsync(int customerId);

    // null = done, otherwise why not. categoryId null = not sorted.
    Task<string?> SetCategoryAsync(int customerId, long transactionId, int? categoryId);
}
