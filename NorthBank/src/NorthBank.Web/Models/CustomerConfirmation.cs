namespace NorthBank.Web.Models;

// the customer's answer to "Was this you?" about a held transfer; no row = not answered yet
public class CustomerConfirmation
{
    public long ConfirmationId { get; set; }
    public long TransactionId { get; set; }
    public string Response { get; set; } = "";   // Recognized / NotRecognized
    public DateTime RespondedAt { get; set; }
}
