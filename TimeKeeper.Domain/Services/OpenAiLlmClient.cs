using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TimeKeeper.Domain.Exceptions;
using TimeKeeper.Domain.Services.Interfaces;

namespace TimeKeeper.Domain.Services;

/// <summary>
///  <see cref="ILlmClient"/> for OpenAI-compatible chat completions endpoints (GitHub Models,
///  OpenAI, Azure OpenAI).
/// </summary>
/// <remarks>
///  The API key is never logged.
/// </remarks>
public class OpenAiLlmClient : ILlmClient
{
    #region constants

    /// <summary>
    ///  Log message templates.
    /// </summary>
    private static class LogMessages
    {
        /// <summary>
        ///  Logged before a retry.
        /// </summary>
        public const string Retrying = "LLM request to {Provider} failed with {Reason}; retrying (attempt {Attempt}).";
    }

    #endregion constants

    #region dependencies

    /// <summary>
    ///  Gets the HTTP client.
    /// </summary>
    private HttpClient Http { get; }

    /// <summary>
    ///  Gets the logger.
    /// </summary>
    private ILogger<OpenAiLlmClient> Logger { get; }

    /// <summary>
    ///  Gets the settings.
    /// </summary>
    private ActivityInsightOptions Options { get; }

    #endregion dependencies

    #region properties

    /// <inheritdoc />
    public string ModelName => this.Options.Model;

    #endregion properties

    #region ctor

    /// <summary>
    ///  Initializes a new instance of the <see cref="OpenAiLlmClient"/> class.
    /// </summary>
    /// <param name="http">The typed HTTP client.</param>
    /// <param name="options">The activity insight settings.</param>
    /// <param name="logger">The logger.</param>
    public OpenAiLlmClient(HttpClient http, IOptions<ActivityInsightOptions> options,
                           ILogger<OpenAiLlmClient> logger)
    {
        this.Http = http;
        this.Options = options.Value;
        this.Logger = logger;
    }

    #endregion ctor

    #region data

    /// <inheritdoc />
    public async Task<string> GetJsonCompletionAsync(string systemPrompt, string userPrompt,
                                                      CancellationToken cancellationToken = default)
    {
        int attempts = Math.Max(0, this.Options.MaxRetries) + 1;

        for (int attempt = 1; ; attempt++)
        {
            string? failure = null;

            try
            {
                return await this.SendOnceAsync(systemPrompt, userPrompt, cancellationToken);
            }
            catch (LlmClientException ex) when (attempt < attempts && IsTransient(ex))
            {
                failure = ex.Message;
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested &&
                                                     attempt < attempts)
            {
                failure = "timeout";
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new LlmClientException(
                    $"The request timed out after {this.Options.TimeoutSeconds} seconds.");
            }

            this.Logger.LogWarning(LogMessages.Retrying, this.Options.Provider, failure, attempt);
        }
    }

    #endregion data

    #region private

    /// <summary>
    ///  Builds the chat completions request.
    /// </summary>
    /// <param name="systemPrompt">The system prompt.</param>
    /// <param name="userPrompt">The user prompt.</param>
    /// <returns>The request message.</returns>
    private HttpRequestMessage BuildRequest(string systemPrompt, string userPrompt)
    {
        var body = new JsonObject
        {
            ["model"] = this.Options.Model,
            ["temperature"] = this.Options.Temperature,
            ["max_tokens"] = this.Options.MaxOutputTokens,
            ["response_format"] = new JsonObject { ["type"] = "json_object" },
            ["messages"] = new JsonArray
            {
                new JsonObject { ["role"] = "system", ["content"] = systemPrompt },
                new JsonObject { ["role"] = "user", ["content"] = userPrompt }
            }
        };

        var request = new HttpRequestMessage(HttpMethod.Post, this.Options.Endpoint)
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json")
        };

        foreach (var header in this.Options.AdditionalHeaders)
        {
            request.Headers.TryAddWithoutValidation(header.Key, header.Value);
        }

        if (this.Options.AuthStyle == LlmAuthStyle.ApiKeyHeader)
        {
            request.Headers.TryAddWithoutValidation(this.Options.ApiKeyHeaderName, this.Options.ApiKey);
        }
        else
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", this.Options.ApiKey);
        }

        return request;
    }

    /// <summary>
    ///  Extracts the assistant message content from a chat completions response.
    /// </summary>
    /// <param name="responseBody">The response body.</param>
    /// <returns>The message content.</returns>
    private static string ExtractContent(string responseBody)
    {
        try
        {
            string? content = JsonNode.Parse(responseBody)?["choices"]?.AsArray().FirstOrDefault()
                                      ?["message"]?["content"]?.GetValue<string>();

            if (!string.IsNullOrWhiteSpace(content)) return content;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            throw new LlmClientException("The response could not be parsed.", ex);
        }

        throw new LlmClientException("The response contained no content.");
    }

    /// <summary>
    ///  Determines whether a failure is worth retrying.
    /// </summary>
    /// <param name="ex">The exception.</param>
    /// <returns>True when the status was 429 or 5xx, or the connection failed.</returns>
    private static bool IsTransient(LlmClientException ex) => ex.Data["Transient"] is true;

    /// <summary>
    ///  Sends a single request with the configured timeout.
    /// </summary>
    /// <param name="systemPrompt">The system prompt.</param>
    /// <param name="userPrompt">The user prompt.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The message content.</returns>
    private async Task<string> SendOnceAsync(string systemPrompt, string userPrompt,
                                             CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(this.Options.TimeoutSeconds));

        using HttpRequestMessage request = this.BuildRequest(systemPrompt, userPrompt);

        try
        {
            using HttpResponseMessage response = await this.Http.SendAsync(request, timeout.Token);
            string body = await response.Content.ReadAsStringAsync(timeout.Token);

            if (!response.IsSuccessStatusCode)
            {
                var failure = new LlmClientException(
                    $"The model endpoint returned HTTP {(int)response.StatusCode}.");
                failure.Data["Transient"] = response.StatusCode == HttpStatusCode.TooManyRequests ||
                                            (int)response.StatusCode >= 500;
                throw failure;
            }

            return ExtractContent(body);
        }
        catch (HttpRequestException ex)
        {
            var failure = new LlmClientException("The model endpoint could not be reached.", ex);
            failure.Data["Transient"] = true;
            throw failure;
        }
    }

    #endregion private
}
