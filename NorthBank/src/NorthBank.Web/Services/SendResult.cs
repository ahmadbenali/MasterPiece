namespace NorthBank.Web.Services;

public enum SendOutcome { Sent, Held, Refused }

// Sent = money moved. Held = sender debited, waiting for a person to approve or reject. Refused = nothing changed.
public record SendResult(SendOutcome Outcome, string? Error = null);
