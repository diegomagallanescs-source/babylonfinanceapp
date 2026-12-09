using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Messages;
using BabylonWealth.Core.Exceptions;
using BabylonWealth.Core.Interfaces.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BabylonWealth.Infrastructure.Services;

/// <summary>Calls Claude through the official Anthropic SDK. One request, text back; no tools, no streaming.</summary>
public class AnthropicAiClient : IAiClient
{
    private readonly AnthropicOptions _options;
    private readonly ILogger<AnthropicAiClient> _logger;
    private readonly Lazy<AnthropicClient> _client;

    public AnthropicAiClient(IOptions<AnthropicOptions> options, ILogger<AnthropicAiClient> logger)
    {
        _options = options.Value;
        _logger = logger;
        _client = new Lazy<AnthropicClient>(() => new AnthropicClient { ApiKey = _options.ApiKey });
    }

    public async Task<AiCompletion> CompleteAsync(string systemPrompt, string userPrompt, int maxOutputTokens, CancellationToken ct = default)
    {
        // Fail with a clear message instead of a confusing 401 from the provider.
        if (string.IsNullOrWhiteSpace(_options.ApiKey))
            throw new ValidationException("AI reviews aren't set up yet: the Anthropic API key is missing on the server.");

        Message response;
        try
        {
            response = await _client.Value.Messages.Create(new MessageCreateParams
            {
                Model = _options.Model,
                MaxTokens = maxOutputTokens,
                System = systemPrompt,
                Messages = [new UserMessageParam { Content = userPrompt }],
                // Thinking is always on for this model; low effort keeps it brief and the bill small.
                OutputConfig = new OutputConfig { Effort = Effort.Low },
            }, ct);
        }
        catch (AnthropicApiException ex)
        {
            _logger.LogWarning(ex, "Anthropic call failed: {Message}", ex.Message);
            throw new AiServiceException("The AI service couldn't complete the review. Check the Anthropic account has credits, then try again.", ex);
        }

        if (response.StopReason == "refusal")
            throw new AiServiceException("The AI declined to review this period. Try a different week or month.");

        var text = string.Concat(response.Content.Select(b => b.Value).OfType<TextBlock>().Select(t => t.Text));
        _logger.LogInformation("AI review used {InputTokens} input and {OutputTokens} output tokens on {Model}.",
            response.Usage.InputTokens, response.Usage.OutputTokens, _options.Model);

        return new AiCompletion(text, _options.Model, response.Usage.InputTokens, response.Usage.OutputTokens);
    }
}
