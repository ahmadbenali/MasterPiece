using System.ComponentModel.DataAnnotations;

namespace NorthBank.Web.DTOs;

public class RegisterDto
{
    [Required(ErrorMessage = "Enter your full name.")]
    [StringLength(150, ErrorMessage = "Name is too long.")]
    public string Name { get; set; } = "";

    [Required(ErrorMessage = "Enter your email.")]
    [EmailAddress(ErrorMessage = "Enter a valid email.")]
    [StringLength(255, ErrorMessage = "Email is too long.")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Enter a password.")]
    [StringLength(128, MinimumLength = 8, ErrorMessage = "Password must be 8 to 128 characters.")]
    public string Password { get; set; } = "";

    [RegularExpression("Checking|Savings", ErrorMessage = "Choose Checking or Savings.")]
    public string AccountType { get; set; } = "Checking";
}