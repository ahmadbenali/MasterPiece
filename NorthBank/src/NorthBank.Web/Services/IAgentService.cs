using NorthBank.Web.DTOs;

namespace NorthBank.Web.Services;

// agents are the users with the Admin role; only a manager may use this
public interface IAgentService
{
    Task<List<AgentRowDto>> GetAsync();

    // null = done, otherwise why not. The manager comes from the cookie, never from the form.
    Task<string?> AddAsync(AddAgentDto dto, int managerId);
    Task<string?> EditAsync(int agentId, AgentFormDto dto, int managerId);
    Task<string?> SetActiveAsync(int agentId, bool active, int managerId);   // suspended = cannot log in
    Task<string?> DeleteAsync(int agentId, int managerId);                   // cannot be undone, but the record stays
}
