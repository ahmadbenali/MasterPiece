using System.Linq.Expressions;
using System.Text.RegularExpressions;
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
    public const int MaxPhotoBytes = 512 * 1024;   // the page sends a 256 x 256 picture, which is always smaller

    private static readonly byte[] PngStart = [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A];

    public async Task<LoginResult> LoginAsync(LoginDto dto, string? device = null)
    {
        // 1. find the user
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == dto.Email);
        if (user is null) return new LoginResult(null);

        // 2. check the password and the status
        var attempt = await TryPasswordAsync(user, dto.Password, device);
        if (attempt is null) return new LoginResult(null);
        if (user.Status is "Pending" or "Rejected")
        {
            db.LoginSessions.Remove(attempt);   // the password was right: asking "am I approved?" must not lock the login
            await db.SaveChangesAsync();
            return new LoginResult(null, user.Status == "Pending"
                ? "Your account is waiting for approval. Our team is checking your information."
                : "Your account was not approved. Reason: "
                    + await db.Customers.Where(c => c.CustomerId == user.UserId).Select(c => c.RejectionReason).SingleOrDefaultAsync());
        }
        if (user.Status != "Active") return new LoginResult(null);

        // 3. success
        attempt.IsSuccessful = true;
        user.LastLoginAt = attempt.LastSeenAt = DateTime.UtcNow;
        if (user.Role == "Customer")   // the link is a customer page
            db.Notifications.Add(Notification.For(user.UserId,
                $"New login: {device ?? "Unknown device"}. If this was not you, log it out and change your password.", "/customer/security"));
        await db.SaveChangesAsync();

        return new LoginResult(new UserDto(user.UserId, user.FullName, user.Email, user.Role, attempt.SessionId));
    }

    // null = wrong password or too many tries. A right password returns the saved try, still marked as failed.
    private async Task<LoginSession?> TryPasswordAsync(User user, string password, string? device = null)
    {
        // 1. save this try as FAILED first, so many tries at the same moment are all counted
        var attempt = new LoginSession { UserId = user.UserId, IsSuccessful = false, StartedAt = DateTime.UtcNow, DeviceName = device };
        db.LoginSessions.Add(attempt);
        await db.SaveChangesAsync();

        // 2. too many failed tries in the last 15 minutes (this one included)?
        var since = DateTime.UtcNow.AddMinutes(-LockMinutes);
        var failedTries = await db.LoginSessions.CountAsync(s =>
            s.UserId == user.UserId && !s.IsSuccessful && s.StartedAt > since);

        if (failedTries > MaxFailedTries)
        {
            db.LoginSessions.Remove(attempt);   // blocked tries must not make the wait longer
            await db.SaveChangesAsync();
            return null;
        }

        // 3. check the password
        return hasher.VerifyHashedPassword(user, user.PasswordHash, password) == PasswordVerificationResult.Failed ? null : attempt;
    }

    public Task<ProfileDto> GetProfileAsync(int userId) => db.Users.Where(u => u.UserId == userId)
        .Select(u => new ProfileDto(u.FullName, u.Email, u.PhoneNumber, u.Role)).SingleAsync();

    public async Task<StaffBadgeDto> GetBadgeAsync(int userId)
    {
        var user = await db.Users.AsNoTracking().SingleAsync(u => u.UserId == userId);
        var logins = await db.LoginSessions.Where(s => s.UserId == userId)
            .OrderByDescending(s => s.StartedAt).ThenByDescending(s => s.SessionId).Take(10)
            .Select(s => new LoginTryDto(s.StartedAt, s.IsSuccessful)).ToListAsync();
        return new StaffBadgeDto($"ST-{user.UserId:D4}", user.FullName, user.Email, user.PhoneNumber, user.Role, user.CreatedAt, logins);
    }

    public Task UpdateProfileAsync(int userId, ProfileFormDto dto)
    {
        var phone = string.IsNullOrWhiteSpace(dto.Phone) ? null : dto.Phone.Trim();
        return db.Users.Where(u => u.UserId == userId).ExecuteUpdateAsync(s => s
            .SetProperty(u => u.FullName, dto.FullName.Trim())
            .SetProperty(u => u.PhoneNumber, phone)
            .SetProperty(u => u.UpdatedAt, DateTime.UtcNow));
    }

    public Task<CustomerProfileDto> GetCustomerProfileAsync(int userId) =>
        (from u in db.Users
         join c in db.Customers on u.UserId equals c.CustomerId
         where u.UserId == userId
         select new CustomerProfileDto(u.FullName, u.DisplayName, u.Email, u.PhoneNumber, c.CustomerNumber, u.CreatedAt,
             db.UserPhotos.Any(p => p.UserId == userId))).SingleAsync();

    public Task UpdateCustomerProfileAsync(int userId, CustomerProfileFormDto dto)
    {
        var name = string.IsNullOrWhiteSpace(dto.DisplayName) ? null : dto.DisplayName.Trim();   // empty = show the full name again
        var phone = string.IsNullOrWhiteSpace(dto.Phone) ? null : dto.Phone.Trim();
        return db.Users.Where(u => u.UserId == userId).ExecuteUpdateAsync(s => s
            .SetProperty(u => u.DisplayName, name)
            .SetProperty(u => u.PhoneNumber, phone)
            .SetProperty(u => u.UpdatedAt, DateTime.UtcNow));
    }

    public Task<byte[]?> GetPhotoAsync(int userId) =>
        db.UserPhotos.Where(p => p.UserId == userId).Select(p => (byte[]?)p.Png).SingleOrDefaultAsync();

    public async Task<string?> SavePhotoAsync(int userId, byte[] png)
    {
        // look at the first bytes: the file name and type come from the browser and can lie
        if (png.Length > MaxPhotoBytes || !png.AsSpan().StartsWith(PngStart)) return "Choose a JPG, PNG or WebP picture.";

        var photo = await db.UserPhotos.SingleOrDefaultAsync(p => p.UserId == userId);
        if (photo is null) db.UserPhotos.Add(photo = new UserPhoto { UserId = userId });
        photo.Png = png;
        try
        {
            await db.SaveChangesAsync();
            return null;
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return "Your photo was just changed. Please try again.";   // a double click: the first one saved it
        }
    }

    public Task RemovePhotoAsync(int userId) => db.UserPhotos.Where(p => p.UserId == userId).ExecuteDeleteAsync();

    // the first step of the popup; the change itself checks the password again
    public Task<string?> CheckPasswordAsync(int userId, string currentPassword) => ChangeLoginAsync(userId, currentPassword, null);

    public Task<string?> ChangeEmailAsync(int userId, ChangeEmailDto dto) =>
        ChangeLoginAsync(userId, dto.CurrentPassword, user => user.Email = dto.Email.Trim());

    public async Task<string?> ChangePasswordAsync(int userId, ChangePasswordDto dto, long keepSessionId = 0)
    {
        var error = await ChangeLoginAsync(userId, dto.CurrentPassword, user => user.PasswordHash = hasher.HashPassword(user, dto.NewPassword));
        if (error is null) await EndOtherSessionsAsync(userId, keepSessionId);   // somebody who knew the old password is out too
        return error;
    }

    // email and password open the account, so an unlocked screen is not enough: ask for the current password again
    private async Task<string?> ChangeLoginAsync(int userId, string currentPassword, Action<User>? change)
    {
        var user = await db.Users.SingleAsync(u => u.UserId == userId);
        var attempt = await TryPasswordAsync(user, currentPassword, "Password check while logged in");
        if (attempt is null) return $"Wrong current password. After {MaxFailedTries} wrong tries, wait {LockMinutes} minutes.";

        db.LoginSessions.Remove(attempt);   // this was not a login
        if (change is not null)
        {
            change(user);
            user.UpdatedAt = DateTime.UtcNow;
        }
        try
        {
            await db.SaveChangesAsync();
            return null;
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return "This email already has an account.";   // the UNIQUE rule on Email refused it
        }
    }

    // runs on every page that needs a login
    // isActivity = false: the page asked by itself, so "last active" stays the same
    public async Task<bool> IsActiveAsync(int userId, long sessionId, bool isActivity = true)
    {
        var session = await db.LoginSessions
            .Where(s => s.SessionId == sessionId && s.UserId == userId && s.IsSuccessful && s.EndedAt == null
                && db.Users.Any(u => u.UserId == userId && u.Status == "Active"))
            .Select(s => new { s.LastSeenAt }).SingleOrDefaultAsync();
        if (session is null) return false;

        // "last active" on the Security page; once a minute is enough
        var now = DateTime.UtcNow;
        if (!isActivity) return true;
        if (session.LastSeenAt is null || session.LastSeenAt < now.AddMinutes(-1))
            await db.LoginSessions.Where(s => s.SessionId == sessionId).ExecuteUpdateAsync(u => u.SetProperty(s => s.LastSeenAt, now));
        return true;
    }

    public Task EndSessionAsync(int userId, long sessionId) => EndAsync(userId, s => s.SessionId == sessionId);

    public Task EndOtherSessionsAsync(int userId, long keepSessionId) => EndAsync(userId, s => s.SessionId != keepSessionId);

    private Task EndAsync(int userId, Expression<Func<LoginSession, bool>> which) => db.LoginSessions
        .Where(s => s.UserId == userId && s.IsSuccessful && s.EndedAt == null).Where(which)
        .ExecuteUpdateAsync(u => u.SetProperty(s => s.EndedAt, DateTime.UtcNow));

    public async Task<string?> RegisterAsync(RegisterDto dto)
    {
        static string? Optional(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

        // the role and the status are fixed here: nobody can sign up as Admin or without approval
        var user = new User
        {
            Email = dto.Email, FullName = dto.Name.Trim(), DisplayName = Optional(dto.Nickname), PhoneNumber = dto.Phone.Trim(),
            Role = "Customer", Status = "Pending", CreatedAt = DateTime.UtcNow,
        };
        user.PasswordHash = hasher.HashPassword(user, dto.Password);

        // all rows are saved, or none
        await using var transaction = await db.Database.BeginTransactionAsync();

        db.Users.Add(user);
        try
        {
            await db.SaveChangesAsync();   // SQL fills user.UserId
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return "This email already has an account. Log in instead.";   // the UNIQUE rule on Email refused it
        }

        db.Customers.Add(new Customer
        {
            CustomerId = user.UserId, CustomerNumber = $"NB-{user.UserId:D4}",
            NationalId = Regex.Replace(dto.NationalId, "[ -]", "").ToUpperInvariant(), DateOfBirth = dto.DateOfBirth,
            Address = dto.Address.Trim(), City = dto.City.Trim(),
            Occupation = Optional(dto.Occupation), Employer = Optional(dto.Employer), MonthlyIncome = dto.MonthlyIncome,
        });
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return "This ID or passport number already has an account.";   // the UNIQUE rule on NationalId refused it
        }

        var account = Account.Open(user.UserId, dto.AccountType);   // one account per customer
        account.Status = "Inactive";   // no money in or out until staff approve the customer
        db.Accounts.Add(account);
        await db.SaveChangesAsync();   // SQL fills account.AccountId

        db.Cards.Add(Card.Issue(account.AccountId));
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return null;
    }
}
