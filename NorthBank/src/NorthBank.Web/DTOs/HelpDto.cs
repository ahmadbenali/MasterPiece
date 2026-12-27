using System.ComponentModel.DataAnnotations;

namespace NorthBank.Web.DTOs;

public class HelpQuestionDto
{
    [Required(ErrorMessage = "Type a question.")]
    [StringLength(300, ErrorMessage = "Use at most 300 characters.")]
    public string Question { get; set; } = "";

    [StringLength(300)]
    public string? Previous { get; set; }   // the question before, so "how do I change it?" makes sense
}

// Numbers come from the database, never from the AI. FromAi = false: the text is the article itself.
public record HelpAnswerDto(string Text, bool FromAi, IReadOnlyList<HelpSourceDto> Sources, HelpNumbersDto? Numbers = null);

public record HelpSourceDto(string Title, string? Url, string? Label);   // Url = the page to open

public record HelpNumbersDto(string Title, IReadOnlyList<HelpNumberDto> Rows);

public record HelpNumberDto(string Name, string Value);
