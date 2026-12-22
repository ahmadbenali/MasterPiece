namespace NorthBank.Web.Services;

// what a model answered, after we checked it
public record LlmOpinion(decimal Score, string Level, string Reasoning);
