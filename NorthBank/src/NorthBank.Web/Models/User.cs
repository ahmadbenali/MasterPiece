namespace NorthBank.Web.Models;

public class User
{
    public int UserId { get; set; }                    // EF sees "UserId" on class "User" = primary key
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";     // never the real password, only a hash
    public string FullName { get; set; } = "";
    public string? DisplayName { get; set; }           // ? = column allows NULL
    public string? PhoneNumber { get; set; }
    public string? ProfilePhotoUrl { get; set; }
    public string Role { get; set; } = "Customer";     // Customer / Admin / Manager
    public string Status { get; set; } = "Active";     // Pending (new customer) / Rejected / Active / Inactive / Suspended / Deleted
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public DateTime? LastLoginAt { get; set; }
}