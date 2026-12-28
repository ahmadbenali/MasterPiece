using NorthBank.Web.DTOs;

namespace NorthBank.Web.Services;

public interface ICustomerOverviewService
{
    Task<CustomerOverviewDto?> GetAsync(int customerId);   // null = not found, or not a customer
}
