namespace ChatTool.Core.Options;

/// <summary>
/// AI provider configuration from appsettings.json (Ai section).
/// Only one provider is active at a time.
/// </summary>
public sealed class AiOptions
{
    public const string SectionName = "Ai";

    /// <summary>
    /// Active provider: openai | anthropic | openrouter | ollama | lmstudio
    /// </summary>
    public string Provider { get; set; } = "lmstudio";

    /// <summary>
    /// Default model id (e.g. gpt-4o-mini, or local model name).
    /// </summary>
    public string Model { get; set; } = "";

    /// <summary>
    /// API key for cloud providers (openai, anthropic, openrouter).
    /// </summary>
    public string? ApiKey { get; set; }

    /// <summary>
    /// Base URL for local / compatible providers.
    /// Defaults: ollama http://localhost:11434, lmstudio http://localhost:1234/v1
    /// </summary>
    public string? BaseUrl { get; set; }
}
