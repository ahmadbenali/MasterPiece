namespace NorthBank.Web.DTOs;

// what one LLM said about a held transfer
public record ModelOpinionDto(string ModelName, decimal Score, string Level, string Reasoning);
