using NorthBank.Web.DTOs;

namespace NorthBank.Web.Services;

public interface IHelpService
{
    // only reads. The role and the user come from the cookie, never from the question.
    Task<HelpAnswerDto> AskAsync(string role, int userId, HelpQuestionDto dto, CancellationToken ct);
}
