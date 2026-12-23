using System.ComponentModel.DataAnnotations.Schema;

namespace NorthBank.Web.Models;

public class Customer
{
    
    [DatabaseGenerated(DatabaseGeneratedOption.None)]
    public int CustomerId { get; set; }                // same value as UserId
    public string CustomerNumber { get; set; } = "";   // e.g. NB-0004
    public string? PinHash { get; set; }               // never the real PIN, only a hash; null = no PIN yet
    public int PinFailedTries { get; set; }            // wrong PINs in a row
    public DateTime? PinLastTryAt { get; set; }
}