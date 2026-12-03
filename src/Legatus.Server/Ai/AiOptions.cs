namespace Legatus.Server.Ai;

/// <summary>The "Ai" section of appsettings.json.</summary>
public sealed class AiOptions
{
    public int MaxTokens { get; set; } = 2048;

    /// <summary>Which provider is tried first, second, ... Names not listed are tried last.</summary>
    public string Order { get; set; } = "Claude, Groq, Gemini, OpenRouter";

    /// <summary>Google model that turns memory texts into vectors (uses the Gemini key). Empty = keyword recall only.</summary>
    public string EmbeddingModel { get; set; } = "gemini-embedding-001";
    public ProviderOptions Claude { get; set; } = new();
    public ProviderOptions Gemini { get; set; } = new();
    public GroqOptions Groq { get; set; } = new();
    public ProviderOptions OpenRouter { get; set; } = new();
}

public class ProviderOptions
{
    public string ApiKey { get; set; } = "";
    public string Model { get; set; } = "";

    /// <summary>A faster, cheaper model for small jobs (routing, memory notes). Falls back to Model.</summary>
    public string QuickModel { get; set; } = "";

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiKey) && !string.IsNullOrWhiteSpace(Model);

    public string ModelFor(string tier) =>
        tier == "quick" && !string.IsNullOrWhiteSpace(QuickModel) ? QuickModel : Model;
}

public sealed class GroqOptions : ProviderOptions
{
    /// <summary>Speech-to-text model used for the microphone button.</summary>
    public string TranscribeModel { get; set; } = "";
}
