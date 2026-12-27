using System.ComponentModel.DataAnnotations;

namespace NorthBank.Web.DTOs;

public class RegisterDto : IValidatableObject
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

    [Required(ErrorMessage = "Enter your phone number.")]
    [RegularExpression(@"\s*\+?[\d ().-]{7,25}\s*", ErrorMessage = "Enter a valid phone number.")]
    public string Phone { get; set; } = "";

    [Required(ErrorMessage = "Enter your date of birth.")]
    public DateOnly? DateOfBirth { get; set; }

    [Required(ErrorMessage = "Enter your national ID or passport number.")]
    [RegularExpression("[ -]*([A-Za-z0-9][ -]*){6,20}", ErrorMessage = "Enter a valid ID or passport number (6 to 20 letters and numbers).")]
    public string NationalId { get; set; } = "";

    [Required(ErrorMessage = "Enter your address.")]
    [StringLength(255, ErrorMessage = "Address is too long.")]
    public string Address { get; set; } = "";

    [Required(ErrorMessage = "Enter your city.")]
    [StringLength(100, ErrorMessage = "City is too long.")]
    public string City { get; set; } = "";

    // optional
    [StringLength(40, ErrorMessage = "Nickname is too long.")]
    public string? Nickname { get; set; }

    [StringLength(100, ErrorMessage = "Occupation is too long.")]
    public string? Occupation { get; set; }

    [StringLength(150, ErrorMessage = "Employer is too long.")]
    public string? Employer { get; set; }

    [Range(0, 1_000_000_000, ErrorMessage = "Enter a valid monthly income.")]
    public decimal? MonthlyIncome { get; set; }

    public static DateOnly LatestBirthDate => DateOnly.FromDateTime(DateTime.UtcNow).AddYears(-18);

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (DateOfBirth > LatestBirthDate) yield return new ValidationResult("You must be 18 or older to open an account.");
        if (DateOfBirth < LatestBirthDate.AddYears(-102)) yield return new ValidationResult("Enter a valid date of birth.");
    }
}