namespace NorthBank.Web.DTOs;

// one row of the ATM page
public record AtmDto(string Name, string City, string Area, decimal Latitude, decimal Longitude, bool IsBranch, string Hours, bool IsOpen);
