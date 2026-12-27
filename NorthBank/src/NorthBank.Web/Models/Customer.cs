using System.ComponentModel.DataAnnotations.Schema;

namespace NorthBank.Web.Models;

public class Customer
{
    
    [DatabaseGenerated(DatabaseGeneratedOption.None)]
    public int CustomerId { get; set; }                // same value as UserId
    public string CustomerNumber { get; set; } = "";   // e.g. NB-0004
    // from the sign-up form; null for customers from before it asked
    public string? NationalId { get; set; }            // ID or passport number: capitals, no spaces or dashes
    public DateOnly? DateOfBirth { get; set; }
    public string? Address { get; set; }
    public string? City { get; set; }
    public string? Occupation { get; set; }
    public string? Employer { get; set; }
    public decimal? MonthlyIncome { get; set; }
    public string? RejectionReason { get; set; }       // the customer sees it when they try to log in
    public string? PinHash { get; set; }               // never the real PIN, only a hash; null = no PIN yet
    public int PinFailedTries { get; set; }            // wrong PINs in a row
    public DateTime? PinLastTryAt { get; set; }
}