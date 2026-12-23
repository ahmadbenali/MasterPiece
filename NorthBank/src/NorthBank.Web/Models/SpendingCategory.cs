namespace NorthBank.Web.Models;

// what a payment was for; the customer chooses it
public class SpendingCategory
{
    public int CategoryId { get; set; }
    public string Name { get; set; } = "";
}
