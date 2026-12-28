namespace NorthBank.Web.DTOs;

public record NotificationDto(string Message, string Link, DateTime CreatedAt, bool IsNew);

public record UnreadDto(int Count, long NewestId);   // NewestId 0 = nothing unread
