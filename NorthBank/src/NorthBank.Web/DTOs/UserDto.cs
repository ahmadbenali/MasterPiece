namespace NorthBank.Web.DTOs;

public record UserDto(int UserId, string FullName, string Email, string Role, long SessionId);   // SessionId = the LoginSessions row of this login