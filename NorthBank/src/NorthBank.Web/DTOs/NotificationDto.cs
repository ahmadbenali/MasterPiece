namespace NorthBank.Web.DTOs;

public record NotificationDto(string Message, string Link, DateTime CreatedAt, bool IsNew);
