using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NorthBank.Web.Data;
using NorthBank.Web.DTOs;
using NorthBank.Web.Models;

namespace NorthBank.Web.Services;

public class AgentService(NorthBankDbContext db, IPasswordHasher<User> hasher) : IAgentService
{
    private const string EmailTaken = "This email already has an account.";

    // never a customer or a manager, whatever id the form sends
    private IQueryable<User> Agents() => db.Users.Where(u => u.Role == "Admin" && u.Status != "Deleted");

    public Task<List<AgentRowDto>> GetAsync() => Agents().OrderBy(u => u.FullName).ThenBy(u => u.UserId)
        .Select(u => new AgentRowDto(u.UserId, u.FullName, u.Email, u.Status, u.LastLoginAt)).ToListAsync();

    public async Task<string?> AddAsync(AddAgentDto dto, int managerId)
    {
        var user = new User { FullName = dto.FullName.Trim(), Email = dto.Email.Trim(), Role = "Admin", CreatedAt = DateTime.UtcNow };
        user.PasswordHash = hasher.HashPassword(user, dto.Password);

        await using var transaction = await db.Database.BeginTransactionAsync();
        db.Users.Add(user);
        if (!await SaveAsync()) return EmailTaken;   // SQL fills user.UserId
        await LogAsync("AddAgent", user.UserId, managerId);
        await transaction.CommitAsync();
        return null;
    }

    public async Task<string?> EditAsync(int agentId, AgentFormDto dto, int managerId)
    {
        var user = await Agents().SingleOrDefaultAsync(u => u.UserId == agentId);
        if (user is null) return "This agent was not found.";
        user.FullName = dto.FullName.Trim();
        user.Email = dto.Email.Trim();
        user.UpdatedAt = DateTime.UtcNow;

        await using var transaction = await db.Database.BeginTransactionAsync();
        if (!await SaveAsync()) return EmailTaken;
        await LogAsync("EditAgent", agentId, managerId);
        await transaction.CommitAsync();
        return null;
    }

    public Task<string?> SetActiveAsync(int agentId, bool active, int managerId) => active
        ? SetStatusAsync(Agents().Where(u => u.Status == "Suspended"), agentId, "Active", "ReactivateAgent", managerId)
        : SetStatusAsync(Agents().Where(u => u.Status == "Active"), agentId, "Suspended", "SuspendAgent", managerId);

    // the row stays, because the audit log and old decisions point to it
    public Task<string?> DeleteAsync(int agentId, int managerId) => SetStatusAsync(Agents(), agentId, "Deleted", "DeleteAgent", managerId);

    private async Task<string?> SetStatusAsync(IQueryable<User> allowed, int agentId, string status, string action, int managerId)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        var changed = await allowed.Where(u => u.UserId == agentId)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.Status, status).SetProperty(u => u.UpdatedAt, DateTime.UtcNow));
        if (changed == 0) return "Nothing changed: somebody already changed this agent, or it was not found.";

        // someone who cannot log in cannot finish their open cases, so give them back to the team
        if (status != "Active")
            await db.FraudAlerts.Where(a => a.AssignedTo == agentId && a.Status == "Pending")
                .ExecuteUpdateAsync(s => s.SetProperty(a => a.AssignedTo, (int?)null));

        await LogAsync(action, agentId, managerId);
        await transaction.CommitAsync();
        return null;
    }

    private async Task<bool> SaveAsync()
    {
        try
        {
            await db.SaveChangesAsync();
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return false;   // the UNIQUE rule on Email refused it
        }
    }

    private Task LogAsync(string action, int agentId, int managerId)
    {
        db.AuditLogs.Add(new AuditLog
        {
            UserId = managerId, Action = action, EntityType = "Agent", EntityId = agentId.ToString(),
            Details = "Role: Manager", CreatedAt = DateTime.UtcNow,
        });
        return db.SaveChangesAsync();
    }
}
