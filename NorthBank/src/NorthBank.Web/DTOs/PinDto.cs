using System.ComponentModel.DataAnnotations;

namespace NorthBank.Web.DTOs;

// the "Create your PIN" page
public class CreatePinDto
{
    [Required(ErrorMessage = "Enter a PIN of 4 numbers.")]
    [RegularExpression("[0-9]{4}", ErrorMessage = "Enter a PIN of 4 numbers.")]
    public string Pin { get; set; } = "";

    [Compare(nameof(Pin), ErrorMessage = "The two PINs are not the same.")]
    public string ConfirmPin { get; set; } = "";
}

// "Transfer PIN" on the Security page
public class ChangePinDto : CreatePinDto
{
    [Required(ErrorMessage = "Enter your current password.")]
    public string CurrentPassword { get; set; } = "";
}
