using NorthBank.Web.DTOs;

namespace NorthBank.Web.Services;

public interface IAuditService
{
    Task<AuditPageDto> GetAsync(AuditFilterDto filter);   // what staff did, newest first
}
