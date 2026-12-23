using NorthBank.Web.DTOs;

namespace NorthBank.Web.Services;

public interface IAuthService
{
    Task<UserDto?> LoginAsync(LoginDto dto, string? device = null);   // null = login failed
    Task<UserDto?> RegisterAsync(RegisterDto dto, string? device = null);   // null = email already used
    Task<bool> IsActiveAsync(int userId, long sessionId);   // false = suspended, or this login was ended
    Task EndSessionAsync(int userId, long sessionId);
    Task EndOtherSessionsAsync(int userId, long keepSessionId);

    // a logged-in user's own details; the user id comes from the cookie, never from the form
    Task<ProfileDto> GetProfileAsync(int userId);
    Task<StaffBadgeDto> GetBadgeAsync(int userId);   // with their latest 10 login tries
    Task UpdateProfileAsync(int userId, ProfileFormDto dto);
    Task<CustomerProfileDto> GetCustomerProfileAsync(int userId);
    Task UpdateCustomerProfileAsync(int userId, CustomerProfileFormDto dto);
    Task<byte[]?> GetPhotoAsync(int userId);                 // null = no photo
    Task<string?> SavePhotoAsync(int userId, byte[] png);    // null = done, otherwise why not
    Task RemovePhotoAsync(int userId);
    Task<string?> CheckPasswordAsync(int userId, string currentPassword);   // null = right, otherwise why not
    Task<string?> ChangeEmailAsync(int userId, ChangeEmailDto dto);         // null = done, otherwise why not
    Task<string?> ChangePasswordAsync(int userId, ChangePasswordDto dto, long keepSessionId = 0);   // null = done; every other login is ended
}