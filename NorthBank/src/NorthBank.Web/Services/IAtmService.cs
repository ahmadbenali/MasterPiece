using NorthBank.Web.DTOs;

namespace NorthBank.Web.Services;

public interface IAtmService
{
    Task<List<AtmDto>> GetAsync(DateTime utcNow);
}
