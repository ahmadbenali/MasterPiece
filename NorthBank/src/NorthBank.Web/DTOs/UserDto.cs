namespace NorthBank.Web.DTOs;

public record UserDto(int UserId, string FullName, string Email, string Role, long SessionId);   // SessionId = the LoginSessions row of this login

// User = null: the login failed. Message says why, but only to somebody who typed the right password.
public record LoginResult(UserDto? User, string? Message = null);
