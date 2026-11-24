using NorthBank.Web.DTOs;

namespace NorthBank.Web.Services;

public interface IAuthService
{
    Task<UserDto?> LoginAsync(LoginDto dto);   // null = login failed
    Task<UserDto?> RegisterAsync(RegisterDto dto);   // null = email already used
}