namespace NorthBank.Web.DTOs;

// FileName null = no file; the file itself is loaded only when somebody downloads it
public record CaseNoteDto(long Id, DateTime At, string Staff, string Text, bool IsDecision, string? FileName);

public record CaseFileDto(string FileName, string ContentType, byte[] Content);
