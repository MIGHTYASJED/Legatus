namespace Legatus.Server.Ai;

/// <summary>
/// One AI company's API (Claude, Gemini, Groq or OpenRouter).
/// Each provider turns a prompt into streamed text; the gateway decides which one to use.
/// </summary>
public interface IAiProvider
{
    string Name { get; }

    bool IsConfigured { get; }

    string ModelFor(string tier);

    /// <summary>Sends the prompt and calls onText with each new piece of the reply as it arrives.</summary>
    Task StreamAsync(
        string prompt,
        string tier,
        Func<string, Task> onText,
        CancellationToken cancellationToken,
        string? apiKey = null);
}

/// <summary>An error returned by a provider's API, with its HTTP status code.</summary>
public sealed class AiProviderException : Exception
{
    public int StatusCode { get; }

    public AiProviderException(int statusCode, string message) : base(message)
    {
        StatusCode = statusCode;
    }
}
