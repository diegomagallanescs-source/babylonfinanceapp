namespace BabylonWealth.Core.Interfaces.Services;

/// <summary>What the model wrote, plus how many tokens the call used (so cost is visible in logs and responses).</summary>
public record AiCompletion(string Text, string Model, long InputTokens, long OutputTokens);

/// <summary>A single "send a prompt, get text back" call to an LLM. Kept tiny so the provider can be swapped or mocked.</summary>
public interface IAiClient
{
    /// <summary>
    /// Sends one request and returns the model's text.
    /// Throws <see cref="Exceptions.ValidationException"/> if no API key is configured and
    /// <see cref="Exceptions.AiServiceException"/> if the provider rejects or fails the call.
    /// </summary>
    Task<AiCompletion> CompleteAsync(string systemPrompt, string userPrompt, int maxOutputTokens, CancellationToken ct = default);
}
