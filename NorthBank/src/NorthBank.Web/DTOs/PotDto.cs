using System.ComponentModel.DataAnnotations;

namespace NorthBank.Web.DTOs;

// what the "New pot" form sends
public class PotFormDto
{
    [Required(ErrorMessage = "Enter a name for the pot."), StringLength(50, ErrorMessage = "The name can have up to 50 characters.")]
    public string Name { get; set; } = "";

    [Range(0.01, 1_000_000, ErrorMessage = "Enter a goal from $0.01 to $1,000,000.")]
    public decimal Goal { get; set; }
}

// what the "Move in" and "Move out" buttons send
public class PotMoveDto
{
    public int PotId { get; set; }
    public string? Direction { get; set; }   // in = account to pot, out = pot to account
    public string? Reference { get; set; }   // one-time, so a double click moves the money once

    [Range(0.01, 1_000_000, ErrorMessage = "Enter an amount from $0.01 to $1,000,000.")]
    public decimal Amount { get; set; }
}

public record PotDto(int PotId, string Name, decimal Goal, decimal Balance)
{
    public bool Reached => Balance >= Goal;
    public int Percent => (int)Math.Min(100, Balance / Goal * 100);   // rounded down, so 100% always means "reached"
}

public record PotsPageDto(AccountDto? Account, List<PotDto> Pots, PotFormDto Form);
