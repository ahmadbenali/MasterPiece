using System.ComponentModel.DataAnnotations;

namespace NorthBank.Web.DTOs;

public class LoginDto
{
    [Required, EmailAddress]
    public string Email { get; set; } = "";

    [Required]
    public string Password { get; set; } = "";

    public bool Remember { get; set; }
    public string? ReturnUrl { get; set; }
}