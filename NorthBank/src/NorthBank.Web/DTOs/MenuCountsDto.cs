namespace NorthBank.Web.DTOs;

// the numbers beside "Live stream" and "Flagged transactions" in the admin menu
public record MenuCountsDto(int Stream, int Flagged);
