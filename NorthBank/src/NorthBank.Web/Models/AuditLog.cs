namespace NorthBank.Web.Models;

// who did what: admin and manager actions, and a customer's change of their own limits
public class AuditLog
{
    public long AuditId { get; set; }
    public int? UserId { get; set; }
    public string Action { get; set; } = "";
    public string EntityType { get; set; } = "";
    public string? EntityId { get; set; }
    public string? Details { get; set; }
    public string? IpAddress { get; set; }
    public DateTime CreatedAt { get; set; }
}
