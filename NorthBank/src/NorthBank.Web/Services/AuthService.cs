using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using NorthBank.Web.Data;
using NorthBank.Web.DTOs;
using NorthBank.Web.Models;
using Microsoft.Data.SqlClient;

namespace NorthBank.Web.Services;

public class AuthService(NorthBankDbContext db, IPasswordHasher<User> hasher) : IAuthService
{
    public const int MaxFailedTries = 5;
    public const int LockMinutes = 15;

    public async Task<UserDto?> LoginAsync(LoginDto dto)
    {
        // 1. find the user
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == dto.Email);
        if (user is null) return null;

        // 2. save this try as FAILED first, so many tries at the same moment are all counted
        var attempt = new LoginSession { UserId = user.UserId, IsSuccessful = false, StartedAt = DateTime.UtcNow };
        db.LoginSessions.Add(attempt);
        await db.SaveChangesAsync();

        // 3. too many failed tries in the last 15 minutes (this one included)?
        var since = DateTime.UtcNow.AddMinutes(-LockMinutes);
        var failedTries = await db.LoginSessions.CountAsync(s =>
            s.UserId == user.UserId && !s.IsSuccessful && s.StartedAt > since);

        if (failedTries > MaxFailedTries)
        {
            db.LoginSessions.Remove(attempt);   // blocked tries must not make the wait longer
            await db.SaveChangesAsync();
            return null;
        }

        // 4. check the status and the password
        if (user.Status != "Active" ||
            hasher.VerifyHashedPassword(user, user.PasswordHash, dto.Password) == PasswordVerificationResult.Failed)
        {
            return null;
        }

        // 5. success
        attempt.IsSuccessful = true;
        user.LastLoginAt = DateTime.UtcNow;
        await db.SaveChangesAsync();

        return new UserDto(user.UserId, user.FullName, user.Email, user.Role);
    }
    public async Task<UserDto?> RegisterAsync(RegisterDto dto)
    {
        // the role is fixed here, so nobody can sign up as Admin
        var user = new User { Email = dto.Email, FullName = dto.Name, Role = "Customer", CreatedAt = DateTime.UtcNow };
        user.PasswordHash = hasher.HashPassword(user, dto.Password);

        // both rows are saved, or none
        await using var transaction = await db.Database.BeginTransactionAsync();

        db.Users.Add(user);
        try
        {
            await db.SaveChangesAsync();   // SQL fills user.UserId
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return null;   // the UNIQUE rule on Email refused it
        }

        db.Customers.Add(new Customer { CustomerId = user.UserId, CustomerNumber = $"NB-{user.UserId:D4}" });
        await db.SaveChangesAsync();

        db.Accounts.Add(Account.Open(user.UserId, dto.AccountType));   // one account per customer
        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        return new UserDto(user.UserId, user.FullName, user.Email, user.Role);
    }
}