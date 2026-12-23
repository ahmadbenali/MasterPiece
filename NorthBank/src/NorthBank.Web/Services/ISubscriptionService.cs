using NorthBank.Web.DTOs;

namespace NorthBank.Web.Services;

// "today" is the UTC date. It is a parameter, so a test can pretend that a month went by.
public interface ISubscriptionService
{
    Task<SubscriptionsPageDto> GetAsync(int customerId, DateOnly today);

    // null = done, otherwise why not. The customer comes from the cookie, never from the form.
    Task<string?> SubscribeAsync(int customerId, int planId, DateOnly firstPayment, DateOnly today);
    Task<string?> SetActiveAsync(int customerId, int subscriptionId, bool active, DateOnly today);   // false = pause
    Task<string?> CancelAsync(int customerId, int subscriptionId);

    // for the background worker only
    Task<List<int>> GetDueAsync(DateOnly today);
    Task PayAsync(int subscriptionId, DateOnly today);
}
