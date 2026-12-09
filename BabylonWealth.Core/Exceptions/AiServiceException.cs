namespace BabylonWealth.Core.Exceptions;

/// <summary>Raised when the AI provider rejects or fails a call (no credits, rate limit, outage, refusal). The message is safe to show the user.</summary>
public class AiServiceException : Exception
{
    public AiServiceException(string message, Exception? inner = null) : base(message, inner) { }
}
