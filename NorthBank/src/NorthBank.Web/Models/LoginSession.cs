using System.ComponentModel.DataAnnotations;

namespace NorthBank.Web.Models;

public class LoginSession
{
    [Key]
    public long SessionId { get; set; }
    public int UserId { get; set; }
    public bool IsSuccessful { get; set; }
    public DateTime StartedAt { get; set; }
    public string? DeviceName { get; set; }      // e.g. "Chrome on Windows"; what the browser says about itself, so only a hint
    public DateTime? LastSeenAt { get; set; }    // null = a failed try
    public DateTime? EndedAt { get; set; }       // logged out here or from another device: its cookie stops working
    public long ReviewedUpTo { get; set; }       // the newest other login this device already said "it's me" about
}