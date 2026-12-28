using System.ComponentModel.DataAnnotations;
using NorthBank.Web.Models;

namespace NorthBank.Web.DTOs;

// what the Fraud rules page shows: the limits now, and who changed them before
public record FraudRulesPageDto(FraudRule Rule, List<RuleChangeDto> History);

public record RuleChangeDto(DateTime At, string Rule, string Change, string Manager);

public class FraudRulesFormDto
{
    // above 0.40, because Medium starts there
    [Range(typeof(decimal), "0.41", "1", ParseLimitsInInvariantCulture = true, ErrorMessage = "The hold score must be from 0.41 to 1.")]
    public decimal HoldScore { get; set; }

    [Range(typeof(decimal), "1", "1000000", ParseLimitsInInvariantCulture = true, ErrorMessage = "The large amount must be from $1 to $1,000,000.")]
    public decimal LargeAmount { get; set; }

    [Range(2, 100, ErrorMessage = "Fast transfers must be from 2 to 100.")]
    public int FastTransfers { get; set; }

    [Range(typeof(decimal), "1", "1000000", ParseLimitsInInvariantCulture = true, ErrorMessage = "The manager amount must be from $1 to $1,000,000.")]
    public decimal ManagerAmount { get; set; }

    [Range(typeof(decimal), "0.41", "1", ParseLimitsInInvariantCulture = true, ErrorMessage = "The manager score must be from 0.41 to 1.")]
    public decimal ManagerScore { get; set; }

    [Required(ErrorMessage = "Explain the reason for this change.")]
    [StringLength(160, ErrorMessage = "The reason is too long.")]
    public string Reason { get; set; } = "";

    public int Version { get; set; }   // the version the page showed
}
