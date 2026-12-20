namespace Bicep.Extension.AzureAISearch.Handlers;

/// <summary>
/// A deployment error raised outside a handler's generic context; the handler base translates it
/// into a Bicep resource error.
/// </summary>
public sealed class SearchExtensionException(string code, string message, string? target = null) : Exception(message)
{
    public string Code { get; } = code;

    public string? Target { get; } = target;
}
