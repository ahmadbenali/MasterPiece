using System.ComponentModel.DataAnnotations;

namespace NorthBank.Web.DTOs;

// the customer's card on the Overview page
public record CardDto(string Last4, string HolderName, DateOnly ExpiresOn, bool IsFrozen, bool OnlinePayments, bool Contactless, decimal DailyLimit);

public class CardSettingsFormDto
{
    public bool OnlinePayments { get; set; }   // a switched-off checkbox is not sent, so it stays false
    public bool Contactless { get; set; }
    public decimal DailyLimit { get; set; }

    [Required(ErrorMessage = "Enter your current password.")]
    public string CurrentPassword { get; set; } = "";
}
