namespace NorthBank.Web.DTOs;

// the Subscriptions page: what the customer has, and what they can still subscribe to
public record SubscriptionsPageDto(DateOnly Today, List<SubscriptionRowDto> Mine, List<PlanDto> Available);

public record SubscriptionRowDto(int SubscriptionId, string Name, decimal Amount, DateOnly NextPaymentDate, string Status, string? LastResult);

public record PlanDto(int PlanId, string Name, decimal Amount);
