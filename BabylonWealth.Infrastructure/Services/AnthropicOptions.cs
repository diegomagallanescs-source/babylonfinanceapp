namespace BabylonWealth.Infrastructure.Services;

/// <summary>
/// Bound from the "Anthropic" config section. The key never lives in appsettings.json:
/// locally use `dotnet user-secrets set "Anthropic:ApiKey" ...`; on Railway use the env var Anthropic__ApiKey.
/// </summary>
public class AnthropicOptions
{
    public const string SectionName = "Anthropic";

    /// <summary>API key from the Anthropic Console (billed separately from a Claude subscription).</summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>Model used for spending reviews. Change in config to trade cost for quality (e.g. claude-sonnet-5-5).</summary>
    public string Model { get; set; } = "claude-opus-5-5";
}
