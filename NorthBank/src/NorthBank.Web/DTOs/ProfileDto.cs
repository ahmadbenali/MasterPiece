using System.ComponentModel.DataAnnotations;

namespace NorthBank.Web.DTOs;

// what the Agent settings page shows about the logged-in staff member
public record ProfileDto(string FullName, string Email, string? Phone, string Role);

// what the Staff credentials page shows about the logged-in staff member
public record StaffBadgeDto(string StaffNumber, string FullName, string Email, string Role, string Status, DateTime CreatedAt,
    List<LoginTryDto> Logins);   // newest first

public record LoginTryDto(DateTime At, bool IsSuccessful);

// what the customer's Profile page shows
public record CustomerProfileDto(string FullName, string? DisplayName, string Email, string? Phone, string CustomerNumber,
    DateTime CreatedAt, bool HasPhoto)
{
    public string ShownName => DisplayName ?? FullName;
}

// a customer cannot change their full name: the people they pay see it on the transfer
public class CustomerProfileFormDto
{
    [StringLength(40, ErrorMessage = "Display name is too long.")]
    public string? DisplayName { get; set; }

    [RegularExpression(@"\s*\+?[\d ().-]{7,25}\s*", ErrorMessage = "Enter a valid phone number.")]
    public string? Phone { get; set; }
}

public class ProfileFormDto
{
    [Required(ErrorMessage = "Enter your full name.")]
    [StringLength(150, ErrorMessage = "Name is too long.")]
    public string FullName { get; set; } = "";

    [RegularExpression(@"\s*\+?[\d ().-]{7,25}\s*", ErrorMessage = "Enter a valid phone number.")]
    [StringLength(30, ErrorMessage = "Phone number is too long.")]
    public string? Phone { get; set; }
}

public class ChangeEmailDto
{
    [Required(ErrorMessage = "Enter your email.")]
    [EmailAddress(ErrorMessage = "Enter a valid email.")]
    [StringLength(255, ErrorMessage = "Email is too long.")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Enter your current password.")]
    public string CurrentPassword { get; set; } = "";
}

public class ChangePasswordDto
{
    [Required(ErrorMessage = "Enter your current password.")]
    public string CurrentPassword { get; set; } = "";

    [Required(ErrorMessage = "Enter a new password.")]
    [StringLength(128, MinimumLength = 12, ErrorMessage = "The new password must be 12 to 128 characters.")]
    public string NewPassword { get; set; } = "";

    [Compare(nameof(NewPassword), ErrorMessage = "The new passwords do not match.")]
    public string ConfirmPassword { get; set; } = "";
}
