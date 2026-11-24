using System.ComponentModel.DataAnnotations;

namespace NorthBank.Web.Models;

public class LoginSession
{
    [Key]
    public long SessionId { get; set; }
    public int UserId { get; set; }
    public bool IsSuccessful { get; set; }
    public DateTime StartedAt { get; set; }
}