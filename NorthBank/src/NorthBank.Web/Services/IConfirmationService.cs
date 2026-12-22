using NorthBank.Web.DTOs;

namespace NorthBank.Web.Services;

// "Was this you?" The answer only helps staff decide: it never moves money
public interface IConfirmationService
{
    Task<List<PendingConfirmationDto>> GetPendingAsync(int customerId);   // this customer's held transfers without an answer

    // null = saved, otherwise why not. The customer id comes from the cookie, never from the form.
    Task<string?> AnswerAsync(int customerId, long transactionId, bool recognized);

    Task<List<ConfirmationRowDto>> GetAllAsync(int take);   // for staff: every transfer that was held, waiting ones first
}
