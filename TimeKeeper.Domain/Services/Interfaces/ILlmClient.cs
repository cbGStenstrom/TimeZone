namespace TimeKeeper.Domain.Services.Interfaces;

/// <summary>
///  Sends prompts to a large language model and returns its JSON reply.
/// </summary>
public interface ILlmClient
{
    /// <summary>
    ///  Gets the model identifier used by the client.
    /// </summary>
    string ModelName { get; }

    /// <summary>
    ///  Requests a JSON completion.
    /// </summary>
    /// <param name="systemPrompt">The system prompt.</param>
    /// <param name="userPrompt">The user prompt.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The raw JSON text returned by the model.</returns>
    /// <exception cref="TimeKeeper.Domain.Exceptions.LlmClientException">
    ///  Thrown when the request fails, times out, or returns no content.
    /// </exception>
    Task<string> GetJsonCompletionAsync(string systemPrompt, string userPrompt,
                                        CancellationToken cancellationToken = default);
}
