using System.ComponentModel.DataAnnotations;

namespace NorthBank.Web.DTOs;

// one row on the manager's "Agent management" page
public record AgentRowDto(int UserId, string FullName, string Email, string Status, DateTime? LastLoginAt);

public class AgentFormDto
{
    [Required(ErrorMessage = "Enter the agent's full name.")]
    [StringLength(150, ErrorMessage = "Name is too long.")]
    public string FullName { get; set; } = "";

    [Required(ErrorMessage = "Enter the agent's email.")]
    [EmailAddress(ErrorMessage = "Enter a valid email.")]
    [StringLength(255, ErrorMessage = "Email is too long.")]
    public string Email { get; set; } = "";
}

public class AddAgentDto : AgentFormDto
{
    [Required(ErrorMessage = "Enter a first password.")]
    [StringLength(128, MinimumLength = 12, ErrorMessage = "The first password must be 12 to 128 characters.")]
    public string Password { get; set; } = "";
}
