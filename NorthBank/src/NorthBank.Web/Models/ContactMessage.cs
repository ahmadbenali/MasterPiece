namespace NorthBank.Web.Models;

// what a visitor wrote in the contact form on the homepage
public class ContactMessage
{
    public const int MaxLength = 1000;

    public long ContactMessageId { get; set; }
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";      // typed by the visitor, nobody checked that it is theirs
    public string Subject { get; set; } = "";
    public string Text { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public DateTime? HandledAt { get; set; }     // null = new
    public int? HandledByUserId { get; set; }    // the staff member
}
