namespace SharedKernel.Errors;

public static class GeminiErrors
{
    public static readonly ApplicationError NoCandidates = new("Gemini.NoCandidates", "Gemini API returned no candidates.");
    public static readonly ApplicationError NoContent = new("Gemini.NoContent", "Gemini API response contained no content.");
    public static readonly ApplicationError NoText = new("Gemini.NoText", "Gemini API response contained no text content.");
    public static readonly ApplicationError DeserializationFailed = new("Gemini.DeserializationFailed", "Failed to deserialize Gemini API response.");
    
    public static ApplicationError RequestFailed(string message) => new("Gemini.RequestFailed", $"Gemini API request failed: {message}");
}
