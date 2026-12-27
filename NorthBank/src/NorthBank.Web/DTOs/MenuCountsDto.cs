namespace NorthBank.Web.DTOs;

// the numbers beside "Live stream", "Flagged transactions" and "Messages" (only the new ones) in the admin menu
public record MenuCountsDto(int Stream, int Flagged, int Messages);
