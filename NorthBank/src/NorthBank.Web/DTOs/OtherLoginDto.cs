namespace NorthBank.Web.DTOs;

// another open login of the same customer, for the "Is this you?" popup
public record OtherLoginDto(long SessionId, string? DeviceName, DateTime StartedAt);
