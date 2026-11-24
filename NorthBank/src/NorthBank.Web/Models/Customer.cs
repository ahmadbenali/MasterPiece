using System.ComponentModel.DataAnnotations.Schema;

namespace NorthBank.Web.Models;

public class Customer
{
    
    [DatabaseGenerated(DatabaseGeneratedOption.None)]
    public int CustomerId { get; set; }                // same value as UserId
    public string CustomerNumber { get; set; } = "";   // e.g. NB-0004
}