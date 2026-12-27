using System.ComponentModel.DataAnnotations;
using NorthBank.Web.Models;

namespace NorthBank.Web.DTOs;

// the contact form on the homepage
public class ContactFormDto
{
    [Required(ErrorMessage = "Enter your name.")]
    [StringLength(150, ErrorMessage = "Name is too long.")]
    public string Name { get; set; } = "";

    [Required(ErrorMessage = "Enter your email.")]
    [EmailAddress(ErrorMessage = "Enter a valid email.")]
    [StringLength(255, ErrorMessage = "Email is too long.")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Enter a subject.")]
    [StringLength(150, ErrorMessage = "Subject is too long.")]
    public string Subject { get; set; } = "";

    // The browser sends a new line as two characters but counts it as one, so count it the same way.
    [Required(ErrorMessage = "Write a message.")]
    [StringLength(ContactMessage.MaxLength, ErrorMessage = "Message is too long.")]
    public string Message { get; set => field = value?.ReplaceLineEndings("\n") ?? ""; } = "";

    // a trap for spam bots: people cannot see this field, so only a bot fills it in
    public string? Code { get; set; }
}

public record ContactMessageDto(long Id, string Name, string Email, string Subject, string Text, DateTime CreatedAt, DateTime? HandledAt, string? HandledBy)
{
    // encoded, so an address or a subject cannot add other fields (like bcc) to the email
    public string ReplyLink => $"mailto:{Uri.EscapeDataString(Email).Replace("%40", "@")}?subject={Uri.EscapeDataString("Re: " + Subject)}";
}

// the staff page: new messages (oldest first) and the latest handled ones
public record ContactInboxDto(List<ContactMessageDto> New, List<ContactMessageDto> Handled);
