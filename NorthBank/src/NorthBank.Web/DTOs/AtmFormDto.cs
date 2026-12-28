using System.ComponentModel.DataAnnotations;

namespace NorthBank.Web.DTOs;

// one row on the manager's "ATMs & branches" page
public record AtmAdminRowDto(AtmFormDto Form, string Hours);

public class AtmFormDto
{
    public int AtmId { get; set; }   // 0 = a new location

    [Required(ErrorMessage = "Enter a name.")]
    [StringLength(100, ErrorMessage = "The name is too long.")]
    public string Name { get; set; } = "";

    [Required(ErrorMessage = "Enter a city.")]
    [StringLength(100, ErrorMessage = "The city is too long.")]
    public string City { get; set; } = "";

    [Required(ErrorMessage = "Enter an area.")]
    [StringLength(100, ErrorMessage = "The area is too long.")]
    public string Area { get; set; } = "";

    // a box around Jordan: the opening hours use Jordan time, and swapped numbers are refused
    [Range(29.0, 33.5, ErrorMessage = "The latitude must be in Jordan, from 29 to 33.5.")]
    public decimal Latitude { get; set; }

    [Range(34.8, 39.4, ErrorMessage = "The longitude must be in Jordan, from 34.8 to 39.4.")]
    public decimal Longitude { get; set; }

    public bool IsBranch { get; set; }
    public TimeOnly? OpensAt { get; set; }    // both empty = open 24 hours
    public TimeOnly? ClosesAt { get; set; }
    public bool ClosedOnWeekend { get; set; }
}
