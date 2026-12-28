using NorthBank.Web.DTOs;

namespace NorthBank.Web.Services;

// the limits for the risk score and for who decides; only a manager may change them
public interface IFraudRuleService
{
    Task<FraudRulesPageDto> GetAsync();

    // null = done, otherwise why not. The manager comes from the cookie, never from the form.
    Task<string?> SaveAsync(FraudRulesFormDto dto, int managerId);
}
